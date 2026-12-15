using System.Collections.Concurrent;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Realtime;
using SOPAPPLICATION.Security;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Workflow;
using SOPMODEL.Security;

namespace SOPDB.Services;

public sealed class RealtimeMutationService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    IFieldAccessService fieldAccessService,
    ICurrencyService currencyService,
    IPriceListService priceListService,
    IRealtimeExtendedMutationService? extendedMutationService = null) : IRealtimeMutationService
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new();

    public async Task<RealtimeMutationResult> ApplyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation,
        CancellationToken cancellationToken = default)
    {
        var permissionResource = mutation.Resource switch
        {
            "CODE_SEQUENCE" or "TRANSACTION_SEQUENCE" => PermissionResources.Setting,
            _ => extendedMutationService?.ResolvePermissionResource(mutation.Resource) ?? mutation.Resource
        };
        if (!await permissionChecker.HasPermissionAsync(
                principal, permissionResource, PermissionActions.Edit))
        {
            return Failure("Anda tidak memiliki permission Edit.", mutation.BaseVersion);
        }

        if (RequiresFieldAccessCheck(permissionResource, mutation) &&
            !await fieldAccessService.CanEditAsync(
                principal,
                permissionResource,
                FieldAccessKey(permissionResource, mutation.Field),
                cancellationToken))
        {
            return Failure(
                "Field tidak visible atau bersifat view-only untuk primary role.",
                mutation.BaseVersion);
        }

        var key = $"{mutation.Resource}:{mutation.EntityId}";
        var gate = Locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            return mutation.Resource switch
            {
                PermissionResources.Company => await UpdateCompanyAsync(principal, mutation),
                PermissionResources.Role => await UpdateRoleAsync(principal, mutation),
                PermissionResources.User => await UpdateUserAsync(principal, mutation),
                PermissionResources.Setting => await UpdateSettingAsync(principal, mutation),
                PermissionResources.Currency => await UpdateCurrencyAsync(
                    principal,
                    mutation),
                PermissionResources.SalesPriceList => await UpdatePriceListAsync(
                    principal,
                    PriceListKinds.Sales,
                    mutation),
                PermissionResources.PurchasePriceList => await UpdatePriceListAsync(
                    principal,
                    PriceListKinds.Purchase,
                    mutation),
                PermissionResources.BusinessPartnerGroup =>
                    await UpdateBusinessPartnerGroupAsync(
                        principal,
                        mutation),
                PermissionResources.HolidayCalendar =>
                    await UpdateHolidayCalendarAsync(
                        principal,
                        mutation),
                PermissionResources.Bank => await UpdateBankAsync(
                    principal,
                    mutation),
                PermissionResources.PartnerBankAccount =>
                    await UpdatePartnerBankAccountAsync(
                        principal,
                        mutation),
                PermissionResources.PaymentTerm =>
                    await UpdatePaymentTermAsync(
                        principal,
                        mutation),
                PermissionResources.FinanceAccount =>
                    await UpdateFinanceAccountAsync(
                        principal,
                        mutation),
                PermissionResources.TaxCode =>
                    await UpdateTaxCodeAsync(
                        principal,
                        mutation),
                PermissionResources.FiscalPeriod =>
                    await UpdateFiscalCalendarAsync(
                        principal,
                        mutation),
                PermissionResources.Payment =>
                    await UpdatePaymentAsync(
                        principal,
                        mutation),
                PermissionResources.Task =>
                    await UpdateTaskAsync(
                        principal,
                        mutation,
                        cancellationToken),
                PermissionResources.Purchasing =>
                    await UpdatePurchasingAsync(
                        principal,
                        mutation),
                "CODE_SEQUENCE" => await UpdateCodeSequenceAsync(principal, mutation),
                "TRANSACTION_SEQUENCE" => await UpdateTransactionSequenceAsync(principal, mutation),
                _ when extendedMutationService?.CanHandle(mutation.Resource) == true =>
                    await extendedMutationService.ApplyAsync(principal, mutation, cancellationToken),
                _ => Failure("Resource realtime belum didukung.", mutation.BaseVersion)
            };
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Perubahan ditolak karena nilai unik/relasi tidak valid.",
                mutation.BaseVersion);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message, mutation.BaseVersion);
        }
        catch (JsonException exception)
        {
            return Failure($"Payload realtime tidak valid: {exception.Message}", mutation.BaseVersion);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<RealtimeMutationResult> UpdateCompanyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var company = await db.Companies.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (company is null) return Failure("Company tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(company.Version, mutation, out var conflict)) return conflict;

        object? previousValue = mutation.Field switch
        {
            "referenceCode" => company.ReferenceCode,
            "legalName" => company.LegalName,
            "displayName" => company.DisplayName,
            "taxId" => company.TaxId,
            "registrationNo" => company.RegistrationNo,
            "isPkp" => company.IsPkp,
            "pkpNumber" => company.PkpNumber,
            "businessEntityType" => company.BusinessEntityType,
            "isActive" => company.IsActive,
            "baseCurrencyId" => company.BaseCurrencyId,
            "timezone" => company.Timezone,
            "defaultLanguage" => company.DefaultLanguage,
            "fiscalYearStartMonth" => company.FiscalYearStartMonth,
            "address" => company.Address,
            "phone" => company.Phone,
            "email" => company.Email,
            "website" => company.Website,
            "internalNote" => company.InternalNote,
            _ => throw new InvalidOperationException(
                "Field company tidak dapat diubah.")
        };

        Guid? validatedBaseCurrencyId = null;
        if (mutation.Field == "baseCurrencyId")
        {
            validatedBaseCurrencyId = OptionalGuid(mutation.Value) ??
                throw new InvalidOperationException(
                    "Base Currency wajib dipilih.");
            if (!await db.Currencies.AsNoTracking().AnyAsync(x =>
                    x.Id == validatedBaseCurrencyId.Value &&
                    x.IsActive &&
                    !x.IsDeleted))
            {
                throw new InvalidOperationException(
                    "Base Currency harus memilih Currency aktif.");
            }
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => company.ReferenceCode = OptionalText(mutation.Value, 100),
            "legalName" => company.LegalName = RequiredText(mutation.Value, "Nama legal", 200),
            "displayName" => company.DisplayName = RequiredText(mutation.Value, "Nama tampilan", 200),
            "taxId" => company.TaxId = DigitsOnly(OptionalText(mutation.Value, 30)),
            "registrationNo" => company.RegistrationNo = OptionalText(mutation.Value, 100),
            "isPkp" => company.IsPkp = Boolean(mutation.Value),
            "pkpNumber" => company.PkpNumber = OptionalText(mutation.Value, 100),
            "businessEntityType" => company.BusinessEntityType = OptionalText(mutation.Value, 50),
            "isActive" => company.IsActive = Boolean(mutation.Value),
            "baseCurrencyId" => company.BaseCurrencyId =
                validatedBaseCurrencyId!.Value,
            "timezone" => company.Timezone = RequiredText(mutation.Value, "Zona waktu", 50),
            "defaultLanguage" => company.DefaultLanguage = RequiredText(mutation.Value, "Bahasa", 10),
            "fiscalYearStartMonth" => company.FiscalYearStartMonth = Integer(mutation.Value, 1, 12),
            "address" => company.Address = OptionalText(mutation.Value, 2000),
            "phone" => company.Phone = OptionalText(mutation.Value, 50),
            "email" => company.Email = OptionalText(mutation.Value, 254),
            "website" => company.Website = OptionalText(mutation.Value, 500),
            "internalNote" => company.InternalNote = OptionalText(mutation.Value, 1000),
            _ => throw new InvalidOperationException("Field company tidak dapat diubah.")
        };
        if (company.IsPkp && string.IsNullOrWhiteSpace(company.PkpNumber))
        {
            throw new InvalidOperationException("Nomor pengukuhan wajib untuk perusahaan PKP.");
        }

        company.UpdatedAt = DateTime.UtcNow;
        company.UpdatedBy = ActorId(principal);
        company.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.Company, company.Id,
            $"memperbarui field {mutation.Field} pada company {company.DisplayName}.",
            before: new Dictionary<string, object?>
            {
                [mutation.Field] = previousValue
            },
            after: new Dictionary<string, object?>
            {
                [mutation.Field] = value
            });
        await db.SaveChangesAsync();
        return Success(company.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateTaskAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas user tidak valid.", mutation.BaseVersion);
        }

        var task = await db.WorkTasks.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId,
            cancellationToken);
        if (task is null)
        {
            return Failure("Task tidak ditemukan.", mutation.BaseVersion);
        }

        var isAdministrator = await db.Users.AsNoTracking().AnyAsync(
            x => x.Id == actorId.Value && x.IsBuiltinAdmin,
            cancellationToken);
        if (task.CreatedBy != actorId.Value && !isAdministrator)
        {
            return Failure("Hanya pembuat task atau administrator yang dapat mengedit.", task.Version);
        }
        if (task.Status is TaskStatuses.Done or TaskStatuses.Cancelled)
        {
            return Failure("Task berstatus terminal dan tidak dapat diedit.", task.Version);
        }
        if (Conflict(task.Version, mutation, out var conflict)) return conflict;

        object? value = mutation.Field switch
        {
            "title" => task.Title = RequiredText(mutation.Value, "Judul", 250),
            "description" => task.Description = OptionalText(mutation.Value, 4000),
            "priority" => task.Priority = AllowedText(
                mutation.Value,
                TaskPriorities.All,
                "Prioritas"),
            "startAt" => task.StartAt = await OptionalDateTimeAsync(mutation.Value, "Waktu mulai"),
            "dueAt" => task.DueAt = await OptionalDateTimeAsync(mutation.Value, "Due date"),
            _ => throw new InvalidOperationException("Field task tidak dapat diubah.")
        };

        if (task.StartAt.HasValue && task.DueAt.HasValue && task.DueAt < task.StartAt)
        {
            throw new InvalidOperationException(
                "Due date tidak boleh sebelum waktu mulai.");
        }

        task.Version++;
        AddAudit(
            principal,
            "AUTOSAVE",
            PermissionResources.Task,
            task.Id,
            $"memperbarui field {mutation.Field} pada Task {task.Number}.");
        await db.SaveChangesAsync(cancellationToken);
        return Success(task.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateBankAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var bank = await db.Banks.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (bank is null)
        {
            return Failure("Bank tidak ditemukan.", mutation.BaseVersion);
        }
        if (Conflict(bank.Version, mutation, out var conflict))
        {
            return conflict;
        }

        var prospectiveCountry = mutation.Field == "countryCode"
            ? RequiredText(mutation.Value, "Country", 2)
                .ToUpperInvariant()
            : bank.CountryCode;
        var prospectiveBankCode = mutation.Field == "bankCode"
            ? RequiredText(mutation.Value, "Kode Bank", 30)
                .ToUpperInvariant()
            : bank.BankCode;
        if (prospectiveCountry.Length != 2 ||
            prospectiveCountry.Any(character =>
                !char.IsAsciiLetter(character)))
        {
            throw new InvalidOperationException(
                "Country code wajib dua huruf ISO.");
        }
        if (await db.Banks.AsNoTracking().AnyAsync(x =>
                x.Id != bank.Id &&
                !x.IsDeleted &&
                x.CountryCode == prospectiveCountry &&
                x.BankCode == prospectiveBankCode))
        {
            throw new InvalidOperationException(
                "Kombinasi country dan kode Bank sudah digunakan.");
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => bank.ReferenceCode =
                await UniqueBankReferenceAsync(
                    bank.Id,
                    OptionalText(mutation.Value, 100)),
            "bankCode" => bank.BankCode = prospectiveBankCode,
            "name" => bank.Name =
                RequiredText(mutation.Value, "Nama Bank", 200),
            "shortName" => bank.ShortName =
                OptionalText(mutation.Value, 100),
            "bankType" => bank.BankType =
                BankTypes.All.Contains(
                    RequiredText(mutation.Value, "Tipe Bank", 30))
                    ? RequiredText(
                        mutation.Value,
                        "Tipe Bank",
                        30)
                    : throw new InvalidOperationException(
                        "Tipe Bank tidak valid."),
            "countryCode" => bank.CountryCode = prospectiveCountry,
            "swiftBic" => bank.SwiftBic =
                ValidateSwift(OptionalText(mutation.Value, 20)),
            "website" => bank.Website =
                ValidateWebsite(OptionalText(mutation.Value, 255)),
            "isActive" => bank.IsActive = Boolean(mutation.Value),
            "internalNote" => bank.InternalNote =
                OptionalText(mutation.Value, 2000),
            _ => throw new InvalidOperationException(
                "Field Bank tidak dapat diubah.")
        };
        bank.UpdatedAt = DateTime.UtcNow;
        bank.UpdatedBy = ActorId(principal);
        bank.Version++;
        AddAudit(
            principal,
            "AUTOSAVE",
            PermissionResources.Bank,
            bank.Id,
            $"memperbarui field {mutation.Field} pada Bank {bank.Code}.");
        await db.SaveChangesAsync();
        return Success(bank.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateBusinessPartnerGroupAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var group = await db.BusinessPartnerGroups.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (group is null)
        {
            return Failure(
                "Business Partner Group tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(group.Version, mutation, out var conflict))
        {
            return conflict;
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => group.ReferenceCode =
                await UniqueBusinessPartnerGroupReferenceAsync(
                    group.Id,
                    OptionalText(mutation.Value, 100)),
            "name" => group.Name =
                RequiredText(
                    mutation.Value,
                    "Nama Business Partner Group",
                    150),
            "salesPriceListId" => group.SalesPriceListId =
                OptionalGuid(mutation.Value),
            "purchasePriceListId" => group.PurchasePriceListId =
                OptionalGuid(mutation.Value),
            "paymentTermId" => group.PaymentTermId =
                OptionalGuid(mutation.Value),
            "isActive" => group.IsActive = Boolean(mutation.Value),
            "internalNote" => group.InternalNote =
                OptionalText(mutation.Value, 1000),
            _ => throw new InvalidOperationException(
                "Field Business Partner Group tidak dapat diubah.")
        };
        group.UpdatedAt = DateTime.UtcNow;
        group.UpdatedBy = ActorId(principal) ?? group.UpdatedBy;
        group.Version++;
        AddAudit(
            principal,
            "AUTOSAVE",
            PermissionResources.BusinessPartnerGroup,
            group.Id,
            $"memperbarui field {mutation.Field} pada Business Partner Group {group.Code}.");
        await db.SaveChangesAsync();
        return Success(group.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateHolidayCalendarAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var item = await db.HolidayCalendarEvents.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (item is null)
        {
            return Failure(
                "Holiday Calendar tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(item.Version, mutation, out var conflict))
        {
            return conflict;
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => item.ReferenceCode =
                await UniqueHolidayCalendarReferenceAsync(
                    item.Id,
                    OptionalText(mutation.Value, 100)),
            "name" => item.Name =
                RequiredText(mutation.Value, "Nama Holiday Calendar", 150),
            "companyId" => item.CompanyId =
                RequiredGuid(mutation.Value, "Company"),
            "branchId" => item.BranchId = OptionalGuid(mutation.Value),
            "holidayDate" => item.HolidayDate =
                Date(mutation.Value, "Tanggal Holiday"),
            "holidayType" => item.HolidayType =
                AllowedText(
                    mutation.Value,
                    HolidayCalendarEventTypes.All,
                    "Tipe Holiday Calendar"),
            "isRecurringAnnual" => item.IsRecurringAnnual =
                Boolean(mutation.Value),
            "isActive" => item.IsActive = Boolean(mutation.Value),
            "description" => item.Description =
                OptionalText(mutation.Value, 2000),
            _ => throw new InvalidOperationException(
                "Field Holiday Calendar tidak dapat diubah.")
        };
        item.UpdatedAt = DateTime.UtcNow;
        item.UpdatedBy = ActorId(principal) ?? item.UpdatedBy;
        item.Version++;
        AddAudit(
            principal,
            "AUTOSAVE",
            PermissionResources.HolidayCalendar,
            item.Id,
            $"memperbarui field {mutation.Field} pada Holiday Calendar {item.Code}.");
        await db.SaveChangesAsync();
        return Success(item.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdatePaymentTermAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var term = await db.PaymentTerms.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId &&
                 !x.IsDeleted);
        if (term is not null)
        {
            if (Conflict(term.Version, mutation, out var conflict))
            {
                return conflict;
            }
            if (mutation.Field == "isActive" &&
                Boolean(mutation.Value))
            {
                var percentages = await db.PaymentTermLines
                    .Where(x => x.PaymentTermId == term.Id)
                    .Select(x => x.Percentage)
                    .ToListAsync();
                if (percentages.Count == 0 ||
                    percentages.Sum() != 100m)
                {
                    throw new InvalidOperationException(
                        "Payment Term hanya dapat diaktifkan bila installment berjumlah tepat 100%.");
                }
            }

            object? value = mutation.Field switch
            {
                "referenceCode" => term.ReferenceCode =
                    await UniquePaymentTermReferenceAsync(
                        term.Id,
                        OptionalText(mutation.Value, 100)),
                "name" => term.Name =
                    RequiredText(
                        mutation.Value,
                        "Nama Payment Term",
                        150),
                "appliesTo" => term.AppliesTo =
                    AllowedText(
                        mutation.Value,
                        PaymentTermAppliesTo.All,
                        "Applies to"),
                "businessDayAdjustment" =>
                    term.BusinessDayAdjustment =
                        AllowedText(
                            mutation.Value,
                            PaymentTermBusinessDayAdjustments.All,
                            "Business-day adjustment"),
                "description" => term.Description =
                    OptionalText(mutation.Value, 2000),
                "isActive" => term.IsActive =
                    Boolean(mutation.Value),
                "internalNote" => term.InternalNote =
                    OptionalText(mutation.Value, 2000),
                _ => throw new InvalidOperationException(
                    "Field Payment Term tidak dapat diubah.")
            };
            term.UpdatedAt = DateTime.UtcNow;
            term.UpdatedBy =
                ActorId(principal) ?? term.UpdatedBy;
            term.Version++;
            AddAudit(
                principal,
                "AUTOSAVE",
                PermissionResources.PaymentTerm,
                term.Id,
                $"memperbarui field {mutation.Field} pada Payment Term {term.Code}.");
            await db.SaveChangesAsync();
            return Success(term.Version, value);
        }

        var line = await db.PaymentTermLines.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (line is null)
        {
            return Failure(
                "Payment Term atau installment tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(line.Version, mutation, out var lineConflict))
        {
            return lineConflict;
        }
        term = await db.PaymentTerms.SingleOrDefaultAsync(
            x => x.Id == line.PaymentTermId &&
                 !x.IsDeleted);
        if (term is null)
        {
            return Failure(
                "Payment Term tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (term.IsActive)
        {
            return Failure(
                "Nonaktifkan Payment Term sebelum mengubah installment.",
                line.Version);
        }

        var sequence = mutation.Field == "line.sequenceNo"
            ? Integer(mutation.Value, 1, 1000)
            : line.SequenceNo;
        if (sequence != line.SequenceNo &&
            await db.PaymentTermLines.IgnoreQueryFilters().AsNoTracking().AnyAsync(
                x => x.PaymentTermId == term.Id &&
                     x.Id != line.Id &&
                     x.SequenceNo == sequence))
        {
            throw new InvalidOperationException(
                "Sequence installment sudah digunakan.");
        }
        var percentage = mutation.Field == "line.percentage"
            ? Decimal(mutation.Value, 0.0001m, 100m)
            : line.Percentage;
        if (decimal.Round(percentage, 4) != percentage)
        {
            throw new InvalidOperationException(
                "Percentage maksimum 4 decimal.");
        }
        var totalOther = await db.PaymentTermLines
            .Where(x =>
                x.PaymentTermId == term.Id &&
                x.Id != line.Id)
            .SumAsync(x => (decimal?)x.Percentage) ?? 0m;
        if (totalOther + percentage > 100m)
        {
            throw new InvalidOperationException(
                $"Total installment tidak boleh melebihi 100%. Total installment lain {totalOther:0.####}%.");
        }

        var dueBasis = mutation.Field == "line.dueBasis"
            ? AllowedText(
                mutation.Value,
                PaymentTermDueBases.All,
                "Due basis")
            : line.DueBasis;
        var dueDays = mutation.Field == "line.dueDays"
            ? Integer(mutation.Value, 0, 3650)
            : line.DueDays;
        var dayOfMonth = line.DayOfMonth;
        if (mutation.Field == "line.dueBasis")
        {
            dayOfMonth = dueBasis ==
                PaymentTermDueBases.NextMonthDay
                ? line.DayOfMonth ?? 1
                : null;
        }
        else if (mutation.Field == "line.dayOfMonth")
        {
            if (dueBasis != PaymentTermDueBases.NextMonthDay)
            {
                throw new InvalidOperationException(
                    "Day of month hanya berlaku untuk NextMonthDay.");
            }
            dayOfMonth = Integer(mutation.Value, 1, 31);
        }
        var description = mutation.Field == "line.description"
            ? OptionalText(mutation.Value, 255)
            : line.Description;
        var normalized = PaymentTermService.NormalizeLine(
            percentage,
            dueBasis,
            dueDays,
            dayOfMonth,
            description);

        line.SequenceNo = sequence;
        line.Percentage = normalized.Percentage;
        line.DueBasis = normalized.DueBasis;
        line.DueDays = normalized.DueDays;
        line.DayOfMonth = normalized.DayOfMonth;
        line.Description = normalized.Description;
        line.UpdatedAt = DateTime.UtcNow;
        line.UpdatedBy =
            ActorId(principal) ?? line.UpdatedBy;
        line.Version++;
        term.UpdatedAt = DateTime.UtcNow;
        term.UpdatedBy =
            ActorId(principal) ?? term.UpdatedBy;
        term.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_LINE",
            PermissionResources.PaymentTerm,
            term.Id,
            $"memperbarui {mutation.Field} pada installment {line.SequenceNo} Payment Term {term.Code}.");
        await db.SaveChangesAsync();
        object? lineValue = mutation.Field switch
        {
            "line.sequenceNo" => line.SequenceNo,
            "line.percentage" => line.Percentage,
            "line.dueBasis" => line.DueBasis,
            "line.dueDays" => line.DueDays,
            "line.dayOfMonth" => line.DayOfMonth,
            "line.description" => line.Description,
            _ => throw new InvalidOperationException(
                "Field installment tidak dapat diubah.")
        };
        return Success(line.Version, lineValue);
    }

    private async Task<RealtimeMutationResult> UpdateTaxCodeAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var taxCode = await db.TaxCodes.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (taxCode is not null)
        {
            if (Conflict(taxCode.Version, mutation, out var conflict))
                return conflict;
            object? value = mutation.Field switch
            {
                "referenceCode" => taxCode.ReferenceCode =
                    OptionalText(mutation.Value, 100),
                "governmentCode" => taxCode.GovernmentCode =
                    OptionalText(mutation.Value, 50),
                "name" => taxCode.Name =
                    RequiredText(mutation.Value, "Nama Tax Code", 150),
                "taxType" => taxCode.TaxType =
                    AllowedText(mutation.Value, TaxTypes.All, "Tax Type"),
                "appliesTo" => taxCode.AppliesTo =
                    AllowedText(mutation.Value, TaxAppliesTo.All, "Applies To"),
                "calculationMethod" => throw new InvalidOperationException(
                    "Calculation Method terkunci setelah Tax Rate pertama dibuat."),
                "roundingLevel" => taxCode.RoundingLevel =
                    AllowedText(mutation.Value, TaxRoundingLevels.All,
                        "Rounding Level"),
                "calculationSequence" => taxCode.CalculationSequence =
                    Integer(mutation.Value, 1, 1000),
                "isWithholding" => taxCode.IsWithholding =
                    Boolean(mutation.Value),
                "isRecoverable" => taxCode.IsRecoverable =
                    Boolean(mutation.Value),
                "inputTaxAccountId" => taxCode.InputTaxAccountId =
                    OptionalGuid(mutation.Value),
                "outputTaxAccountId" => taxCode.OutputTaxAccountId =
                    OptionalGuid(mutation.Value),
                "payableAccountId" => taxCode.PayableAccountId =
                    OptionalGuid(mutation.Value),
                "receivableAccountId" => taxCode.ReceivableAccountId =
                    OptionalGuid(mutation.Value),
                "isActive" => taxCode.IsActive = Boolean(mutation.Value),
                "internalNote" => taxCode.InternalNote =
                    OptionalText(mutation.Value, 2000),
                _ => throw new InvalidOperationException(
                    "Field Tax Code tidak dapat diubah.")
            };
            taxCode.UpdatedAt = DateTime.UtcNow;
            taxCode.UpdatedBy = ActorId(principal) ?? taxCode.UpdatedBy;
            taxCode.Version++;
            AddAudit(principal, "AUTOSAVE", PermissionResources.TaxCode,
                taxCode.Id, $"memperbarui field {mutation.Field} pada Tax Code {taxCode.Code}.");
            await db.SaveChangesAsync();
            return Success(taxCode.Version, value);
        }

        var rate = await db.TaxRateVersions.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (rate is null)
            return Failure("Tax Code atau Tax Rate tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(rate.Version, mutation, out var rateConflict))
            return rateConflict;
        if (rate.Status != TaxRateStatuses.Draft)
            return Failure("Hanya Draft Tax Rate yang dapat diubah.", rate.Version);
        taxCode = await db.TaxCodes.SingleAsync(x => x.Id == rate.TaxCodeId);
        var percentage = rate.RatePercentage;
        var fixedAmount = rate.FixedAmount;
        var numerator = rate.TaxableBaseNumerator;
        var denominator = rate.TaxableBaseDenominator;
        var compound = rate.CompoundOnPrevious;
        var from = rate.ValidFrom;
        var to = rate.ValidTo;
        switch (mutation.Field)
        {
            case "ratePercentage":
                percentage = mutation.Value.ValueKind == JsonValueKind.Null
                    ? null : Decimal(mutation.Value, 0, 100);
                break;
            case "fixedAmount":
                fixedAmount = mutation.Value.ValueKind == JsonValueKind.Null
                    ? null : Decimal(mutation.Value, 0, decimal.MaxValue);
                break;
            case "taxableBaseNumerator": numerator = Decimal(mutation.Value, 0, 1000000); break;
            case "taxableBaseDenominator": denominator = Decimal(mutation.Value, 0.00000001m, 1000000); break;
            case "compoundOnPrevious": compound = mutation.Value.GetBoolean(); break;
            case "validFrom":
                from = Date(mutation.Value, "Valid From");
                break;
            case "validTo":
                to = Date(mutation.Value, "Valid To");
                break;
            default:
                throw new InvalidOperationException("Field Tax Rate tidak dapat diubah.");
        }
        TaxCodeService.ValidateRate(
            taxCode.CalculationMethod, percentage, fixedAmount, from, to);
        TaxCodeService.ValidateTaxableBase(numerator, denominator);
        rate.RatePercentage = percentage;
        rate.FixedAmount = fixedAmount;
        rate.TaxableBaseNumerator = numerator;
        rate.TaxableBaseDenominator = denominator;
        rate.CompoundOnPrevious = compound;
        rate.ValidFrom = from;
        rate.ValidTo = to;
        rate.UpdatedAt = DateTime.UtcNow;
        rate.UpdatedBy = ActorId(principal) ?? rate.UpdatedBy;
        rate.Version++;
        AddAudit(principal, "AUTOSAVE_RATE", PermissionResources.TaxCode,
            taxCode.Id, $"memperbarui {mutation.Field} pada Tax Rate v{rate.VersionNo}.");
        await db.SaveChangesAsync();
        object? rateValue = mutation.Field switch
        {
            "ratePercentage" => rate.RatePercentage,
            "fixedAmount" => rate.FixedAmount,
            "taxableBaseNumerator" => rate.TaxableBaseNumerator,
            "taxableBaseDenominator" => rate.TaxableBaseDenominator,
            "compoundOnPrevious" => rate.CompoundOnPrevious,
            "validFrom" => rate.ValidFrom,
            "validTo" => rate.ValidTo,
            _ => null
        };
        return Success(rate.Version, rateValue);
    }

    private async Task<RealtimeMutationResult> UpdateFiscalCalendarAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var year = await db.FiscalYears.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (year is not null)
        {
            if (Conflict(year.Version, mutation, out var conflict))
                return conflict;
            if (year.Status == FiscalYearStatuses.Closed)
                return Failure(
                    "Fiscal Year Closed tidak dapat diubah.",
                    year.Version);
            object? value = mutation.Field switch
            {
                "referenceCode" => year.ReferenceCode =
                    OptionalText(mutation.Value, 100),
                "name" => year.Name =
                    RequiredText(mutation.Value, "Nama Fiscal Year", 100),
                _ => throw new InvalidOperationException(
                    "Field Fiscal Year tidak dapat diubah realtime.")
            };
            year.UpdatedAt = DateTime.UtcNow;
            year.UpdatedBy = ActorId(principal) ?? year.UpdatedBy;
            year.Version++;
            AddAudit(
                principal,
                "AUTOSAVE",
                PermissionResources.FiscalPeriod,
                year.Id,
                $"memperbarui field {mutation.Field} pada Fiscal Year {year.Code}.");
            await db.SaveChangesAsync();
            return Success(year.Version, value);
        }

        var period = await db.FiscalPeriods.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (period is null)
        {
            return Failure(
                "Fiscal Year atau Fiscal Period tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(period.Version, mutation, out var periodConflict))
        {
            return periodConflict;
        }
        year = await db.FiscalYears.SingleOrDefaultAsync(
            x => x.Id == period.FiscalYearId && !x.IsDeleted);
        if (year is null)
        {
            return Failure("Fiscal Year tidak ditemukan.", period.Version);
        }
        if (year.Status != FiscalYearStatuses.Draft)
        {
            return Failure(
                "Fiscal Period hanya dapat diubah realtime saat Fiscal Year masih Draft.",
                period.Version);
        }

        var proposedStart = mutation.Field == "period.startDate"
            ? Date(mutation.Value, "Start Date")
            : period.StartDate;
        var proposedEnd = mutation.Field == "period.endDate"
            ? Date(mutation.Value, "End Date")
            : period.EndDate;
        if (proposedEnd < proposedStart)
        {
            throw new InvalidOperationException(
                "End Date period tidak boleh sebelum Start Date.");
        }
        if (mutation.Field is "period.startDate" or "period.endDate" &&
            await db.FiscalPeriods.AsNoTracking().AnyAsync(x =>
                x.FiscalYearId == year.Id &&
                x.Id != period.Id &&
                x.StartDate <= proposedEnd &&
                proposedStart <= x.EndDate))
        {
            throw new InvalidOperationException(
                "Rentang Fiscal Period bertumpuk dengan period lain.");
        }

        object? periodValue = mutation.Field switch
        {
            "period.name" => period.Name =
                RequiredText(mutation.Value, "Nama Fiscal Period", 100),
            "period.startDate" => period.StartDate = proposedStart,
            "period.endDate" => period.EndDate = proposedEnd,
            _ => throw new InvalidOperationException(
                "Field Fiscal Period tidak dapat diubah realtime.")
        };
        period.UpdatedAt = DateTime.UtcNow;
        period.UpdatedBy = ActorId(principal) ?? period.UpdatedBy;
        period.Version++;
        year.UpdatedAt = DateTime.UtcNow;
        year.UpdatedBy = ActorId(principal) ?? year.UpdatedBy;
        year.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_PERIOD",
            PermissionResources.FiscalPeriod,
            year.Id,
            $"memperbarui {mutation.Field} pada {year.Code}-P{period.PeriodNo:00}.");
        await db.SaveChangesAsync();
        return Success(period.Version, periodValue);
    }

    private async Task<RealtimeMutationResult> UpdateFinanceAccountAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (account is not null)
        {
            if (account.Status != FinanceAccountStatuses.Draft)
            {
                return Failure(
                    "Account aktif harus diubah melalui revision draft.",
                    account.Version);
            }
            if (Conflict(account.Version, mutation, out var conflict))
            {
                return conflict;
            }

            var value = await ApplyAccountDraftFieldAsync(
                account,
                mutation);
            account.UpdatedAt = DateTime.UtcNow;
            account.UpdatedBy = ActorId(principal) ?? account.UpdatedBy;
            account.Version++;
            AddAudit(
                principal,
                "AUTOSAVE_DRAFT",
                PermissionResources.FinanceAccount,
                account.Id,
                $"memperbarui field {mutation.Field} pada draft account {account.Code}.");
            await db.SaveChangesAsync();
            return Success(account.Version, value);
        }

        var request = await db.FinanceAccountChangeRequests
            .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
        if (request is null)
        {
            return await UpdateFinanceAccountSubtypeAsync(
                principal,
                mutation);
        }
        if (request.Status != FinanceAccountApprovalStatuses.Draft ||
            request.ChangeType != FinanceAccountChangeTypes.Update)
        {
            return Failure(
                "Hanya revision Draft yang dapat diubah.",
                request.Version);
        }
        if (Conflict(request.Version, mutation, out var requestConflict))
        {
            return requestConflict;
        }

        var data = FinanceAccountService.Deserialize(
            request.ProposedDataJson);
        var (updated, proposedValue) = await ApplyAccountDraftFieldAsync(
            data,
            mutation);
        request.ProposedDataJson = FinanceAccountService.Serialize(updated);
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = ActorId(principal) ?? request.UpdatedBy;
        request.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_REVISION",
            PermissionResources.FinanceAccount,
            request.FinanceAccountId,
            $"memperbarui field {mutation.Field} pada revision {request.RevisionNo}.");
        await db.SaveChangesAsync();
        return Success(request.Version, proposedValue);
    }

    private async Task<RealtimeMutationResult> UpdatePaymentAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var payment = await db.Payments.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (payment is null)
        {
            return Failure("Payment tidak ditemukan.", mutation.BaseVersion);
        }
        if (Conflict(payment.Version, mutation, out var conflict))
        {
            return conflict;
        }
        if (payment.Status != PaymentStatuses.Draft)
        {
            return Failure(
                "Hanya Draft Payment yang dapat diubah melalui autosave realtime.",
                payment.Version);
        }

        var direction = payment.Direction;
        var branchId = payment.BranchId;
        var businessPartnerId = payment.BusinessPartnerId;
        var currencyId = payment.CurrencyId;
        var paymentMethodId = payment.PaymentMethodId;
        var cashBankAccountId = payment.CashBankAccountId;
        var partnerBankAccountId = payment.PartnerBankAccountId;
        var transactionDate = payment.TransactionDate;
        var valueDate = payment.ValueDate;
        var amount = payment.Amount;
        var exchangeRateSnapshot = payment.ExchangeRateSnapshot;
        var referenceNumber = payment.ReferenceNumber;
        var note = payment.Note;

        object? value;
        switch (mutation.Field)
        {
            case "direction":
                direction = AllowedText(
                    mutation.Value,
                    PaymentDirections.All,
                    "Direction");
                value = direction;
                break;
            case "branchId":
                branchId = RequiredGuid(mutation.Value, "Branch");
                value = branchId;
                break;
            case "businessPartnerId":
                businessPartnerId = OptionalGuid(mutation.Value);
                value = businessPartnerId;
                break;
            case "currencyId":
                currencyId = RequiredGuid(mutation.Value, "Currency");
                value = currencyId;
                break;
            case "paymentMethodId":
                paymentMethodId =
                    RequiredGuid(mutation.Value, "Payment Method");
                value = paymentMethodId;
                break;
            case "cashBankAccountId":
                cashBankAccountId = OptionalGuid(mutation.Value);
                value = cashBankAccountId;
                break;
            case "partnerBankAccountId":
                partnerBankAccountId = OptionalGuid(mutation.Value);
                value = partnerBankAccountId;
                break;
            case "transactionDate":
                transactionDate = Date(mutation.Value, "Transaction Date");
                value = transactionDate;
                break;
            case "valueDate":
                valueDate = Date(mutation.Value, "Value Date");
                value = valueDate;
                break;
            case "amount":
                amount = Decimal(
                    mutation.Value,
                    0.000000000001m,
                    decimal.MaxValue);
                value = amount;
                break;
            case "exchangeRateSnapshot":
                exchangeRateSnapshot = Decimal(
                    mutation.Value,
                    0.000000000001m,
                    decimal.MaxValue);
                value = exchangeRateSnapshot;
                break;
            case "referenceNumber":
                referenceNumber = OptionalText(mutation.Value, 70);
                value = referenceNumber;
                break;
            case "note":
                note = OptionalText(mutation.Value, 1000);
                value = note;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Payment tidak dapat diubah.");
        }

        if (payment.AppliedAmount > 0m &&
            (direction != payment.Direction ||
             branchId != payment.BranchId ||
             businessPartnerId != payment.BusinessPartnerId ||
             currencyId != payment.CurrencyId))
        {
            throw new InvalidOperationException(
                "Payment yang sudah memiliki allocation tidak boleh mengubah direction, branch, partner, atau currency.");
        }
        if (amount < payment.AppliedAmount)
        {
            throw new InvalidOperationException(
                "Amount Payment tidak boleh lebih kecil dari applied amount.");
        }
        if (valueDate < transactionDate)
        {
            throw new InvalidOperationException(
                "Value date tidak boleh lebih awal dari transaction date.");
        }

        await ValidatePaymentDraftAsync(
            direction,
            branchId,
            businessPartnerId,
            currencyId,
            paymentMethodId,
            cashBankAccountId,
            partnerBankAccountId);

        payment.Direction = direction;
        payment.BranchId = branchId;
        payment.BusinessPartnerId = businessPartnerId;
        payment.CurrencyId = currencyId;
        payment.PaymentMethodId = paymentMethodId;
        payment.CashBankAccountId = cashBankAccountId;
        payment.PartnerBankAccountId = partnerBankAccountId;
        payment.TransactionDate = transactionDate;
        payment.ValueDate = valueDate;
        payment.Amount = amount;
        payment.ExchangeRateSnapshot = exchangeRateSnapshot;
        payment.ReferenceNumber = referenceNumber;
        payment.Note = note;
        payment.UpdatedAt = DateTime.UtcNow;
        payment.UpdatedBy = ActorId(principal) ?? payment.UpdatedBy;
        payment.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_DRAFT",
            PermissionResources.Payment,
            payment.Id,
            $"memperbarui field {mutation.Field} pada Draft Payment {payment.Number}.");
        await db.SaveChangesAsync();
        return Success(payment.Version, value);
    }

    private async Task ValidatePaymentDraftAsync(
        string direction,
        Guid branchId,
        Guid? businessPartnerId,
        Guid currencyId,
        Guid paymentMethodId,
        Guid? cashBankAccountId,
        Guid? partnerBankAccountId)
    {
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == branchId && x.IsActive))
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }
        if (businessPartnerId.HasValue &&
            !await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == businessPartnerId && x.IsActive))
        {
            throw new InvalidOperationException(
                "Business Partner tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == currencyId &&
                     x.IsActive &&
                     !x.IsDeleted))
        {
            throw new InvalidOperationException("Currency tidak valid.");
        }

        var method = await db.PaymentMethods.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == paymentMethodId &&
                     x.IsActive &&
                     !x.IsDeleted);
        if (method is null)
        {
            throw new InvalidOperationException(
                "Payment Method tidak valid.");
        }
        if (direction == PaymentDirections.Inbound &&
            !method.SupportsInbound)
        {
            throw new InvalidOperationException(
                "Payment Method tidak mendukung inbound payment.");
        }
        if (direction == PaymentDirections.Outbound &&
            !method.SupportsOutbound)
        {
            throw new InvalidOperationException(
                "Payment Method tidak mendukung outbound payment.");
        }
        if (method.RequiresBankAccount &&
            !cashBankAccountId.HasValue)
        {
            throw new InvalidOperationException(
                "Cash/Bank Account wajib untuk Payment Method ini.");
        }
        var cashAccountError = await SOPDB.Finance.CashBankAccountPolicy.ValidateAsync(db, cashBankAccountId, currencyId);
        if (cashAccountError is not null) throw new InvalidOperationException(cashAccountError);

        if (!partnerBankAccountId.HasValue)
        {
            return;
        }
        if (!businessPartnerId.HasValue)
        {
            throw new InvalidOperationException(
                "Partner Bank Account membutuhkan Business Partner.");
        }
        if (!await db.PartnerBankAccounts.AsNoTracking().AnyAsync(
                x => x.Id == partnerBankAccountId &&
                     x.BusinessPartnerId == businessPartnerId &&
                     x.CurrencyId == currencyId &&
                     x.IsActive &&
                     !x.IsDeleted))
        {
            throw new InvalidOperationException(
                "Partner Bank Account tidak valid untuk partner/currency Payment.");
        }
    }

    private async Task<RealtimeMutationResult> UpdatePurchasingAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var request = await db.PurchaseRequests.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (request is not null)
        {
            return await UpdatePurchaseRequestDraftAsync(
                principal,
                request,
                mutation);
        }

        var order = await db.PurchaseOrders.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (order is not null)
        {
            return await UpdatePurchaseOrderDraftAsync(
                principal,
                order,
                mutation);
        }

        return Failure("Dokumen Purchasing tidak ditemukan.", mutation.BaseVersion);
    }

    private async Task<RealtimeMutationResult> UpdatePurchaseRequestDraftAsync(
        ClaimsPrincipal principal,
        PurchaseRequest request,
        RealtimeMutation mutation)
    {
        if (Conflict(request.Version, mutation, out var conflict))
        {
            return conflict;
        }
        if (request.Status != PurchaseRequestStatuses.Draft)
        {
            return Failure(
                "Hanya Draft Purchase Request yang dapat diubah melalui autosave realtime.",
                request.Version);
        }
        if (TryParsePurchasingLineField(
                mutation.Field,
                out var lineId,
                out var lineField))
        {
            return await UpdatePurchaseRequestLineDraftAsync(
                principal,
                request,
                lineId,
                lineField,
                mutation);
        }

        var branchId = request.BranchId;
        var departmentId = request.DepartmentId;
        var warehouseId = request.WarehouseId;
        var currencyId = request.CurrencyId;
        var requesterUserId = request.RequesterUserId;
        var requestDate = request.RequestDate;
        var requiredDate = request.RequiredDate;
        var sourceType = request.SourceType;
        var sourceReference = request.SourceReference;
        var note = request.Note;

        object? value;
        switch (mutation.Field)
        {
            case "branchId":
                branchId = RequiredGuid(mutation.Value, "Branch");
                value = branchId;
                break;
            case "departmentId":
                departmentId = RequiredGuid(mutation.Value, "Department");
                value = departmentId;
                break;
            case "warehouseId":
                warehouseId = OptionalGuid(mutation.Value);
                value = warehouseId;
                break;
            case "currencyId":
                currencyId = RequiredGuid(mutation.Value, "Currency");
                value = currencyId;
                break;
            case "requesterUserId":
                requesterUserId = RequiredGuid(
                    mutation.Value,
                    "Requester");
                value = requesterUserId;
                break;
            case "requestDate":
                requestDate = Date(mutation.Value, "Request Date");
                value = requestDate;
                break;
            case "requiredDate":
                requiredDate = Date(mutation.Value, "Required Date");
                value = requiredDate;
                break;
            case "sourceType":
                sourceType = RequiredText(
                    mutation.Value,
                    "Source Type",
                    30);
                value = sourceType;
                break;
            case "sourceReference":
                sourceReference = OptionalText(mutation.Value, 100);
                value = sourceReference;
                break;
            case "note":
                note = OptionalText(mutation.Value, 1000);
                value = note;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Purchase Request tidak dapat diubah.");
        }

        if (requiredDate < requestDate)
        {
            throw new InvalidOperationException(
                "Required Date tidak boleh lebih awal dari Request Date.");
        }

        await ValidatePurchaseRequestDraftAsync(
            branchId,
            departmentId,
            warehouseId,
            currencyId,
            requesterUserId);

        request.BranchId = branchId;
        request.DepartmentId = departmentId;
        request.WarehouseId = warehouseId;
        request.CurrencyId = currencyId;
        request.RequesterUserId = requesterUserId;
        request.RequestDate = requestDate;
        request.RequiredDate = requiredDate;
        request.SourceType = sourceType;
        request.SourceReference = sourceReference;
        request.Note = note;
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = ActorId(principal) ?? request.UpdatedBy;
        request.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_DRAFT",
            PermissionResources.Purchasing,
            request.Id,
            $"memperbarui field {mutation.Field} pada Draft Purchase Request {request.Number}.");
        await db.SaveChangesAsync();
        return Success(request.Version, value);
    }

    private async Task ValidatePurchaseRequestDraftAsync(
        Guid branchId,
        Guid departmentId,
        Guid? warehouseId,
        Guid currencyId,
        Guid requesterUserId)
    {
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == branchId && x.IsActive))
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }
        if (!await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == departmentId && x.IsActive))
        {
            throw new InvalidOperationException("Department tidak valid.");
        }
        if (warehouseId.HasValue &&
            !await db.Warehouses.AsNoTracking().AnyAsync(
                x => x.Id == warehouseId && x.IsActive))
        {
            throw new InvalidOperationException("Warehouse tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == currencyId &&
                     x.IsActive &&
                     x.IsPurchaseEnabled &&
                     !x.IsDeleted))
        {
            throw new InvalidOperationException("Currency tidak valid.");
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == requesterUserId &&
                     x.Status == UserStatuses.Active &&
                     !x.IsDeleted))
        {
            throw new InvalidOperationException("Requester tidak valid.");
        }
    }

    private async Task<RealtimeMutationResult> UpdatePurchaseRequestLineDraftAsync(
        ClaimsPrincipal principal,
        PurchaseRequest request,
        Guid lineId,
        string lineField,
        RealtimeMutation mutation)
    {
        var line = await db.PurchaseRequestLines.SingleOrDefaultAsync(
            x => x.Id == lineId &&
                 x.PurchaseRequestId == request.Id);
        if (line is null)
        {
            return Failure(
                "Line Purchase Request tidak ditemukan.",
                request.Version);
        }

        var productId = line.ProductId;
        var needType = line.NeedType;
        var uom = line.Uom;
        var requestedQuantity = line.RequestedQuantity;
        var requiredDate = line.RequiredDate;
        var suggestedSupplierId = line.SuggestedSupplierId;
        var estimatedUnitPrice = line.EstimatedUnitPrice;
        var note = line.Note;

        object? value;
        switch (lineField)
        {
            case "productId":
                productId = RequiredGuid(mutation.Value, "Product");
                value = productId;
                break;
            case "needType":
                needType = AllowedText(
                    mutation.Value,
                    PurchaseNeedTypes.All,
                    "Need Type");
                value = needType;
                break;
            case "uom":
                uom = RequiredText(mutation.Value, "UOM", 30)
                    .ToUpperInvariant();
                value = uom;
                break;
            case "requestedQuantity":
                requestedQuantity = Decimal(
                    mutation.Value,
                    0.000000000001m,
                    decimal.MaxValue);
                value = requestedQuantity;
                break;
            case "requiredDate":
                requiredDate = Date(mutation.Value, "Required Date");
                value = requiredDate;
                break;
            case "suggestedSupplierId":
                suggestedSupplierId = OptionalGuid(mutation.Value);
                value = suggestedSupplierId;
                break;
            case "estimatedUnitPrice":
                estimatedUnitPrice = Decimal(
                    mutation.Value,
                    0m,
                    decimal.MaxValue);
                value = estimatedUnitPrice;
                break;
            case "note":
                note = OptionalText(mutation.Value, 500);
                value = note;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Purchase Request Line tidak dapat diubah.");
        }

        if (requestedQuantity < line.SourcedQuantity)
        {
            throw new InvalidOperationException(
                "Requested quantity tidak boleh lebih kecil dari sourced quantity.");
        }
        if (requiredDate < request.RequestDate)
        {
            throw new InvalidOperationException(
                "Required date line tidak boleh lebih awal dari request date.");
        }

        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == productId &&
                     x.IsActive &&
                     x.IsPurchasable);
        if (product is null)
        {
            throw new InvalidOperationException(
                "Product tidak valid untuk purchasing.");
        }
        if (needType == PurchaseNeedTypes.Stock &&
            !request.WarehouseId.HasValue)
        {
            throw new InvalidOperationException(
                "Warehouse wajib untuk kebutuhan stock.");
        }
        if (needType == PurchaseNeedTypes.Stock &&
            !product.IsInventoryItem)
        {
            throw new InvalidOperationException(
                "Need Type Stock membutuhkan Product inventory item.");
        }
        if (needType == PurchaseNeedTypes.Service &&
            product.IsInventoryItem)
        {
            throw new InvalidOperationException(
                "Need Type Service membutuhkan Product jasa/non inventory.");
        }
        if (suggestedSupplierId.HasValue &&
            !await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == suggestedSupplierId &&
                     x.IsActive &&
                     (x.PartnerType == "Supplier" ||
                      x.PartnerType == "Both")))
        {
            throw new InvalidOperationException(
                "Suggested Supplier tidak valid.");
        }

        var previousTotal = line.EstimatedLineTotal;
        line.ProductId = productId;
        line.NeedType = needType;
        line.Uom = uom;
        line.RequestedQuantity = requestedQuantity;
        line.RequiredDate = requiredDate;
        line.SuggestedSupplierId = suggestedSupplierId;
        line.EstimatedUnitPrice = estimatedUnitPrice;
        line.Note = note;
        line.Version++;

        var nextTotal = line.EstimatedLineTotal;
        request.EstimatedTotal = Math.Max(
            0m,
            request.EstimatedTotal + nextTotal - previousTotal);
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = ActorId(principal) ?? request.UpdatedBy;
        request.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_LINE",
            PermissionResources.Purchasing,
            line.Id,
            $"memperbarui field {lineField} pada line {line.LineNumber} Purchase Request {request.Number}.");
        await db.SaveChangesAsync();
        return Success(request.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdatePurchaseOrderDraftAsync(
        ClaimsPrincipal principal,
        PurchaseOrder order,
        RealtimeMutation mutation)
    {
        if (Conflict(order.Version, mutation, out var conflict))
        {
            return conflict;
        }
        if (order.Status != PurchaseOrderStatuses.Draft)
        {
            return Failure(
                "Hanya Draft Purchase Order yang dapat diubah melalui autosave realtime.",
                order.Version);
        }
        if (TryParsePurchasingLineField(
                mutation.Field,
                out var lineId,
                out var lineField))
        {
            return await UpdatePurchaseOrderLineDraftAsync(
                principal,
                order,
                lineId,
                lineField,
                mutation);
        }

        var supplierId = order.SupplierId;
        var branchId = order.BranchId;
        var departmentId = order.DepartmentId;
        var warehouseId = order.WarehouseId;
        var currencyId = order.CurrencyId;
        var paymentTermId = order.PaymentTermId;
        var orderDate = order.OrderDate;
        var requiredDate = order.RequiredDate;
        var exchangeRateSnapshot = order.ExchangeRateSnapshot;
        var freightAmount = order.FreightAmount;
        var note = order.Note;

        object? value;
        switch (mutation.Field)
        {
            case "supplierId":
                supplierId = RequiredGuid(mutation.Value, "Supplier");
                value = supplierId;
                break;
            case "branchId":
                branchId = RequiredGuid(mutation.Value, "Branch");
                value = branchId;
                break;
            case "departmentId":
                departmentId = RequiredGuid(mutation.Value, "Department");
                value = departmentId;
                break;
            case "warehouseId":
                warehouseId = OptionalGuid(mutation.Value);
                value = warehouseId;
                break;
            case "currencyId":
                currencyId = RequiredGuid(mutation.Value, "Currency");
                value = currencyId;
                break;
            case "paymentTermId":
                paymentTermId = OptionalGuid(mutation.Value);
                value = paymentTermId;
                break;
            case "orderDate":
                orderDate = Date(mutation.Value, "Order Date");
                value = orderDate;
                break;
            case "requiredDate":
                requiredDate = Date(mutation.Value, "Required Date");
                value = requiredDate;
                break;
            case "exchangeRateSnapshot":
                exchangeRateSnapshot = Decimal(
                    mutation.Value,
                    0.000000000001m,
                    decimal.MaxValue);
                value = exchangeRateSnapshot;
                break;
            case "freightAmount":
                freightAmount = Decimal(
                    mutation.Value,
                    0m,
                    decimal.MaxValue);
                value = freightAmount;
                break;
            case "note":
                note = OptionalText(mutation.Value, 1000);
                value = note;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Purchase Order tidak dapat diubah.");
        }

        if (requiredDate < orderDate)
        {
            throw new InvalidOperationException(
                "Required Date tidak boleh lebih awal dari Order Date.");
        }

        await ValidatePurchaseOrderDraftAsync(
            supplierId,
            branchId,
            departmentId,
            warehouseId,
            currencyId,
            paymentTermId);

        order.SupplierId = supplierId;
        order.BranchId = branchId;
        order.DepartmentId = departmentId;
        order.WarehouseId = warehouseId;
        order.CurrencyId = currencyId;
        order.PaymentTermId = paymentTermId;
        order.OrderDate = orderDate;
        order.RequiredDate = requiredDate;
        order.ExchangeRateSnapshot = exchangeRateSnapshot;
        order.FreightAmount = freightAmount;
        order.TotalAmount = order.SubtotalAmount + order.TaxAmount + freightAmount;
        order.Note = note;
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = ActorId(principal) ?? order.UpdatedBy;
        order.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_DRAFT",
            PermissionResources.Purchasing,
            order.Id,
            $"memperbarui field {mutation.Field} pada Draft Purchase Order {order.Number}.");
        await db.SaveChangesAsync();
        return Success(order.Version, value);
    }

    private async Task ValidatePurchaseOrderDraftAsync(
        Guid supplierId,
        Guid branchId,
        Guid departmentId,
        Guid? warehouseId,
        Guid currencyId,
        Guid? paymentTermId)
    {
        if (!await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == supplierId &&
                     x.IsActive &&
                     (x.PartnerType == "Supplier" ||
                      x.PartnerType == "Both")))
        {
            throw new InvalidOperationException("Supplier tidak valid.");
        }
        if (!await db.Branches.AsNoTracking().AnyAsync(
                x => x.Id == branchId && x.IsActive))
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }
        if (!await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == departmentId && x.IsActive))
        {
            throw new InvalidOperationException("Department tidak valid.");
        }
        if (warehouseId.HasValue &&
            !await db.Warehouses.AsNoTracking().AnyAsync(
                x => x.Id == warehouseId && x.IsActive))
        {
            throw new InvalidOperationException("Warehouse tidak valid.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == currencyId &&
                     x.IsActive &&
                     x.IsPurchaseEnabled &&
                     !x.IsDeleted))
        {
            throw new InvalidOperationException("Currency tidak valid.");
        }
        if (paymentTermId.HasValue &&
            !await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id == paymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted &&
                     (x.AppliesTo == PaymentTermAppliesTo.Purchase ||
                      x.AppliesTo == PaymentTermAppliesTo.Both)))
        {
            throw new InvalidOperationException(
                "Payment Term tidak valid untuk Purchasing.");
        }
    }

    private async Task<RealtimeMutationResult> UpdatePurchaseOrderLineDraftAsync(
        ClaimsPrincipal principal,
        PurchaseOrder order,
        Guid lineId,
        string lineField,
        RealtimeMutation mutation)
    {
        var line = await db.PurchaseOrderLines.SingleOrDefaultAsync(
            x => x.Id == lineId &&
                 x.PurchaseOrderId == order.Id);
        if (line is null)
        {
            return Failure(
                "Line Purchase Order tidak ditemukan.",
                order.Version);
        }

        var orderedQuantity = line.OrderedQuantity;
        var previousOrderedQuantity = line.OrderedQuantity;
        var unitPrice = line.UnitPrice;
        var discountAmount = line.DiscountAmount;
        var taxAmount = line.TaxAmount;
        var note = line.Note;

        object? value;
        switch (lineField)
        {
            case "orderedQuantity":
                orderedQuantity = Decimal(
                    mutation.Value,
                    0.000000000001m,
                    decimal.MaxValue);
                value = orderedQuantity;
                break;
            case "unitPrice":
                unitPrice = Decimal(
                    mutation.Value,
                    0m,
                    decimal.MaxValue);
                value = unitPrice;
                break;
            case "discountAmount":
                discountAmount = Decimal(
                    mutation.Value,
                    0m,
                    decimal.MaxValue);
                value = discountAmount;
                break;
            case "taxAmount":
                taxAmount = Decimal(
                    mutation.Value,
                    0m,
                    decimal.MaxValue);
                value = taxAmount;
                break;
            case "note":
                note = OptionalText(mutation.Value, 500);
                value = note;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Purchase Order Line tidak dapat diubah.");
        }

        if (orderedQuantity < line.ReceivedQuantity + line.CancelledQuantity ||
            orderedQuantity < line.InvoicedQuantity)
        {
            throw new InvalidOperationException(
                "Ordered quantity tidak boleh lebih kecil dari quantity yang sudah diterima/dibatalkan/diinvoice.");
        }
        var gross = orderedQuantity * unitPrice;
        if (discountAmount > gross)
        {
            throw new InvalidOperationException(
                "Diskon line PO tidak boleh melebihi nilai bruto.");
        }

        var orderedQuantityChanged =
            orderedQuantity != previousOrderedQuantity;
        PurchaseRequestLine? requestLine = null;
        PurchaseRequest? request = null;
        if (line.PurchaseRequestLineId.HasValue && orderedQuantityChanged)
        {
            requestLine = await db.PurchaseRequestLines.SingleOrDefaultAsync(
                x => x.Id == line.PurchaseRequestLineId);
            if (requestLine is null)
            {
                throw new InvalidOperationException(
                    "Source line Purchase Request tidak valid.");
            }
            var otherSourcedQuantity =
                requestLine.SourcedQuantity - line.OrderedQuantity;
            if (orderedQuantity > requestLine.RequestedQuantity - otherSourcedQuantity)
            {
                var remaining =
                    requestLine.RequestedQuantity - otherSourcedQuantity;
                throw new InvalidOperationException(
                    $"Quantity PO untuk line {requestLine.LineNumber} melebihi sisa PR {remaining:N2}.");
            }
            request = await db.PurchaseRequests.SingleOrDefaultAsync(
                x => x.Id == requestLine.PurchaseRequestId);
        }

        line.OrderedQuantity = orderedQuantity;
        line.UnitPrice = unitPrice;
        line.DiscountAmount = discountAmount;
        line.TaxAmount = taxAmount;
        line.LineTotal = gross - discountAmount + taxAmount;
        line.Note = note;
        line.Version++;

        if (requestLine is not null && orderedQuantityChanged)
        {
            requestLine.SourcedQuantity =
                requestLine.SourcedQuantity -
                previousOrderedQuantity +
                orderedQuantity;
            requestLine.Version++;
        }

        var allLines = await db.PurchaseOrderLines
            .Where(x => x.PurchaseOrderId == order.Id)
            .ToListAsync();
        order.SubtotalAmount = allLines.Sum(
            x => x.OrderedQuantity * x.UnitPrice - x.DiscountAmount);
        order.DiscountAmount = allLines.Sum(x => x.DiscountAmount);
        order.TaxAmount = allLines.Sum(x => x.TaxAmount);
        order.TotalAmount =
            order.SubtotalAmount + order.TaxAmount + order.FreightAmount;
        order.UpdatedAt = DateTime.UtcNow;
        order.UpdatedBy = ActorId(principal) ?? order.UpdatedBy;
        order.Version++;

        if (request is not null)
        {
            await RefreshPurchaseRequestSourcingStatusAsync(request);
        }

        AddAudit(
            principal,
            "AUTOSAVE_LINE",
            PermissionResources.Purchasing,
            line.Id,
            $"memperbarui field {lineField} pada line {line.LineNumber} Purchase Order {order.Number}.");
        await db.SaveChangesAsync();
        return Success(order.Version, value);
    }

    private async Task RefreshPurchaseRequestSourcingStatusAsync(
        PurchaseRequest request)
    {
        if (request.Status is not (
            PurchaseRequestStatuses.Approved or
            PurchaseRequestStatuses.PartiallySourced or
            PurchaseRequestStatuses.FullySourced))
        {
            return;
        }

        var lines = await db.PurchaseRequestLines
            .Where(x => x.PurchaseRequestId == request.Id)
            .ToListAsync();
        var nextStatus = lines.Count > 0 &&
            lines.All(x => x.SourcedQuantity >= x.RequestedQuantity)
            ? PurchaseRequestStatuses.FullySourced
            : lines.Any(x => x.SourcedQuantity > 0m)
                ? PurchaseRequestStatuses.PartiallySourced
                : PurchaseRequestStatuses.Approved;
        if (request.Status == nextStatus)
        {
            return;
        }

        request.Status = nextStatus;
        request.UpdatedAt = DateTime.UtcNow;
        request.Version++;
    }

    private async Task<RealtimeMutationResult>
        UpdateFinanceAccountSubtypeAsync(
            ClaimsPrincipal principal,
            RealtimeMutation mutation)
    {
        var subtype = await db.FinanceAccountSubtypes
            .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
        if (subtype is null)
        {
            return Failure(
                "Draft account, revision, atau Account Subtype tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(subtype.Version, mutation, out var conflict))
        {
            return conflict;
        }
        var isUsed = await db.FinanceAccounts.AsNoTracking().AnyAsync(
            x => x.AccountSubtypeId == subtype.Id && !x.IsDeleted);
        if (isUsed &&
            mutation.Field is
                "subtype.accountTypeId" or
                "subtype.systemBehaviorKey")
        {
            throw new InvalidOperationException(
                "Type dan system behavior subtype yang sudah digunakan bersifat terkunci.");
        }
        if (subtype.IsSystem &&
            mutation.Field is
                "subtype.accountTypeId" or
                "subtype.systemBehaviorKey")
        {
            throw new InvalidOperationException(
                "Struktur system subtype tidak dapat diubah.");
        }

        object? value;
        switch (mutation.Field)
        {
            case "subtype.name":
                value = subtype.Name = RequiredText(
                    mutation.Value,
                    "Nama Subtype",
                    100);
                break;
            case "subtype.accountTypeId":
                var accountTypeId = RequiredGuid(
                    mutation.Value,
                    "Account Type");
                if (!await db.FinanceAccountTypes.AsNoTracking().AnyAsync(
                        x => x.Id == accountTypeId && x.IsActive))
                {
                    throw new InvalidOperationException(
                        "Account Type aktif wajib dipilih.");
                }
                value = subtype.AccountTypeId = accountTypeId;
                break;
            case "subtype.systemBehaviorKey":
                value = subtype.SystemBehaviorKey = RequiredText(
                    mutation.Value,
                    "System Behavior Key",
                    50).ToUpperInvariant();
                break;
            case "subtype.isActive":
                var active = Boolean(mutation.Value);
                if (!active &&
                    await db.FinanceAccounts.AsNoTracking().AnyAsync(
                        x => x.AccountSubtypeId == subtype.Id &&
                             !x.IsDeleted &&
                             x.Status ==
                                FinanceAccountStatuses.Active))
                {
                    throw new InvalidOperationException(
                        "Subtype yang dipakai account aktif tidak dapat dinonaktifkan.");
                }
                value = subtype.IsActive = active;
                break;
            default:
                throw new InvalidOperationException(
                    "Field Account Subtype tidak dapat diubah.");
        }
        subtype.UpdatedAt = DateTime.UtcNow;
        subtype.UpdatedBy = ActorId(principal) ?? subtype.UpdatedBy;
        subtype.Version++;
        AddAudit(
            principal,
            "AUTOSAVE_SUBTYPE",
            PermissionResources.FinanceAccount,
            subtype.Id,
            $"memperbarui field {mutation.Field} pada Account Subtype {subtype.Code}.");
        await db.SaveChangesAsync();
        return Success(subtype.Version, value);
    }

    private async Task<object?> ApplyAccountDraftFieldAsync(
        FinanceAccount account,
        RealtimeMutation mutation)
    {
        if (mutation.Field == "accountTypeId")
        {
            var typeId = RequiredGuid(mutation.Value, "Account Type");
            var type = await db.FinanceAccountTypes.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == typeId && x.IsActive) ??
                throw new InvalidOperationException(
                    "Account Type aktif wajib dipilih.");
            account.AccountTypeId = type.Id;
            account.NormalBalance = type.NormalBalance;
            return type.Id;
        }
        if (mutation.Field == "accountSubtypeId")
        {
            var subtypeId = RequiredGuid(
                mutation.Value,
                "Account Subtype");
            if (!await db.FinanceAccountSubtypes.AsNoTracking().AnyAsync(
                    x => x.Id == subtypeId && x.IsActive))
            {
                throw new InvalidOperationException(
                    "Account Subtype aktif wajib dipilih.");
            }
            return account.AccountSubtypeId = subtypeId;
        }
        if (mutation.Field == "parentAccountId")
        {
            var parentId = OptionalGuid(mutation.Value);
            if (parentId == account.Id ||
                parentId.HasValue &&
                !await db.FinanceAccounts.AsNoTracking().AnyAsync(
                    x => x.Id == parentId &&
                         !x.IsDeleted &&
                         x.Status == FinanceAccountStatuses.Active &&
                         !x.IsPostable))
            {
                throw new InvalidOperationException(
                    "Parent wajib account header aktif dan bukan dirinya sendiri.");
            }
            return account.ParentAccountId = parentId;
        }
        if (mutation.Field == "currencyId")
        {
            var currencyId = OptionalGuid(mutation.Value);
            if (currencyId.HasValue &&
                !await db.Currencies.AsNoTracking().AnyAsync(
                    x => x.Id == currencyId &&
                         x.IsActive &&
                         !x.IsDeleted))
            {
                throw new InvalidOperationException(
                    "Fixed Currency harus memilih Currency aktif.");
            }
            return account.CurrencyId = currencyId;
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => account.ReferenceCode =
                OptionalText(mutation.Value, 100),
            "accountNumber" => account.AccountNumber =
                RequiredText(mutation.Value, "Account Number", 50)
                    .ToUpperInvariant(),
            "name" => account.Name =
                RequiredText(mutation.Value, "Nama Account", 200),
            "isPostable" => account.IsPostable =
                Boolean(mutation.Value),
            "isControlAccount" => account.IsControlAccount =
                Boolean(mutation.Value),
            "allowManualJournal" => account.AllowManualJournal =
                Boolean(mutation.Value),
            "requiresReconciliation" =>
                account.RequiresReconciliation =
                    Boolean(mutation.Value),
            "systemAccountKey" => account.SystemAccountKey =
                OptionalText(mutation.Value, 50)?.ToUpperInvariant(),
            "internalNote" => account.InternalNote =
                OptionalText(mutation.Value, 2000),
            _ => throw new InvalidOperationException(
                "Field draft account tidak dapat diubah.")
        };
        if (account.IsControlAccount)
        {
            account.AllowManualJournal = false;
            if (mutation.Field == "allowManualJournal" &&
                Boolean(mutation.Value))
            {
                throw new InvalidOperationException(
                    "Control account wajib menolak manual journal.");
            }
        }
        return value;
    }

    private async Task<(FinanceAccountDraftData Data, object? Value)>
        ApplyAccountDraftFieldAsync(
            FinanceAccountDraftData data,
            RealtimeMutation mutation)
    {
        object? value;
        switch (mutation.Field)
        {
            case "referenceCode":
                value = OptionalText(mutation.Value, 100);
                return (data with { ReferenceCode = (string?)value }, value);
            case "accountNumber":
                value = RequiredText(
                    mutation.Value,
                    "Account Number",
                    50).ToUpperInvariant();
                return (data with { AccountNumber = (string)value }, value);
            case "name":
                value = RequiredText(
                    mutation.Value,
                    "Nama Account",
                    200);
                return (data with { Name = (string)value }, value);
            case "parentAccountId":
                var parentId = OptionalGuid(mutation.Value);
                if (parentId.HasValue &&
                    !await db.FinanceAccounts.AsNoTracking().AnyAsync(
                        x => x.Id == parentId &&
                             !x.IsDeleted &&
                             x.Status == FinanceAccountStatuses.Active &&
                             !x.IsPostable))
                {
                    throw new InvalidOperationException(
                        "Parent wajib account header aktif.");
                }
                return (data with { ParentAccountId = parentId }, parentId);
            case "accountTypeId":
                var typeId = RequiredGuid(mutation.Value, "Account Type");
                if (!await db.FinanceAccountTypes.AsNoTracking().AnyAsync(
                        x => x.Id == typeId && x.IsActive))
                {
                    throw new InvalidOperationException(
                        "Account Type aktif wajib dipilih.");
                }
                return (data with { AccountTypeId = typeId }, typeId);
            case "accountSubtypeId":
                var subtypeId = RequiredGuid(
                    mutation.Value,
                    "Account Subtype");
                if (!await db.FinanceAccountSubtypes.AsNoTracking().AnyAsync(
                        x => x.Id == subtypeId && x.IsActive))
                {
                    throw new InvalidOperationException(
                        "Account Subtype aktif wajib dipilih.");
                }
                return (data with { AccountSubtypeId = subtypeId }, subtypeId);
            case "isPostable":
                value = Boolean(mutation.Value);
                return (data with { IsPostable = (bool)value }, value);
            case "isControlAccount":
                value = Boolean(mutation.Value);
                return (
                    data with
                    {
                        IsControlAccount = (bool)value,
                        AllowManualJournal =
                            (bool)value ? false : data.AllowManualJournal
                    },
                    value);
            case "allowManualJournal":
                value = Boolean(mutation.Value);
                if (data.IsControlAccount && (bool)value)
                {
                    throw new InvalidOperationException(
                        "Control account wajib menolak manual journal.");
                }
                return (data with { AllowManualJournal = (bool)value }, value);
            case "requiresReconciliation":
                value = Boolean(mutation.Value);
                return (
                    data with { RequiresReconciliation = (bool)value },
                    value);
            case "currencyId":
                var currencyId = OptionalGuid(mutation.Value);
                if (currencyId.HasValue &&
                    !await db.Currencies.AsNoTracking().AnyAsync(
                        x => x.Id == currencyId &&
                             x.IsActive &&
                             !x.IsDeleted))
                {
                    throw new InvalidOperationException(
                        "Fixed Currency harus memilih Currency aktif.");
                }
                return (data with { CurrencyId = currencyId }, currencyId);
            case "systemAccountKey":
                value = OptionalText(
                    mutation.Value,
                    50)?.ToUpperInvariant();
                return (data with { SystemAccountKey = (string?)value }, value);
            case "status":
                value = AllowedText(
                    mutation.Value,
                    [
                        FinanceAccountStatuses.Active,
                        FinanceAccountStatuses.Inactive
                    ],
                    "Status");
                return (data with { Status = (string)value }, value);
            case "internalNote":
                value = OptionalText(mutation.Value, 2000);
                return (data with { InternalNote = (string?)value }, value);
            default:
                throw new InvalidOperationException(
                    "Field revision account tidak dapat diubah.");
        }
    }

    private async Task<RealtimeMutationResult>
        UpdatePartnerBankAccountAsync(
            ClaimsPrincipal principal,
            RealtimeMutation mutation)
    {
        var account = await db.PartnerBankAccounts.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (account is null)
        {
            return Failure(
                "Rekening Business Partner tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(account.Version, mutation, out var conflict))
        {
            return conflict;
        }

        var primaries = await db.PartnerBankAccountPrimaries
            .Where(x => x.PartnerBankAccountId == account.Id)
            .ToListAsync();
        Guid? validatedBankId = null;
        Guid? validatedCurrencyId = null;
        if (mutation.Field == "bankId")
        {
            validatedBankId = OptionalGuid(mutation.Value) ??
                throw new InvalidOperationException("Bank wajib dipilih.");
            if (!await db.Banks.AsNoTracking().AnyAsync(x =>
                    x.Id == validatedBankId &&
                    x.IsActive &&
                    !x.IsDeleted))
            {
                throw new InvalidOperationException(
                    "Bank aktif tidak ditemukan.");
            }
        }
        if (mutation.Field == "currencyId")
        {
            if (primaries.Count > 0)
            {
                throw new InvalidOperationException(
                    "Pindahkan atau hapus primary mapping sebelum Currency rekening diubah.");
            }
            validatedCurrencyId = OptionalGuid(mutation.Value) ??
                throw new InvalidOperationException(
                    "Currency wajib dipilih.");
            if (!await db.Currencies.AsNoTracking().AnyAsync(x =>
                    x.Id == validatedCurrencyId &&
                    x.IsActive &&
                    !x.IsDeleted))
            {
                throw new InvalidOperationException(
                    "Currency aktif tidak ditemukan.");
            }
        }
        var purpose = mutation.Field == "purpose"
            ? RequiredText(mutation.Value, "Purpose", 20)
            : account.Purpose;
        if (!BankAccountPurposes.All.Contains(purpose))
        {
            throw new InvalidOperationException(
                "Purpose rekening tidak valid.");
        }
        if (primaries.Any(x =>
                !BankAccountPurposes.Supports(
                    purpose,
                    x.Direction)))
        {
            throw new InvalidOperationException(
                "Purpose baru tidak mendukung primary direction aktif.");
        }
        if (mutation.Field == "isActive" &&
            !Boolean(mutation.Value) &&
            primaries.Count > 0)
        {
            throw new InvalidOperationException(
                "Pindahkan atau hapus primary mapping sebelum rekening dinonaktifkan.");
        }

        object? value = mutation.Field switch
        {
            "referenceCode" => account.ReferenceCode =
                await UniquePartnerBankReferenceAsync(
                    account.Id,
                    OptionalText(mutation.Value, 100)),
            "bankId" => account.BankId = validatedBankId!.Value,
            "bankBranchName" => account.BankBranchName =
                OptionalText(mutation.Value, 150),
            "accountHolderName" => account.AccountHolderName =
                RequiredText(
                    mutation.Value,
                    "Nama pemilik rekening",
                    200),
            "currencyId" => account.CurrencyId =
                validatedCurrencyId!.Value,
            "swiftBic" => account.SwiftBic =
                ValidateSwift(OptionalText(mutation.Value, 20)),
            "purpose" => account.Purpose = purpose,
            "isActive" => account.IsActive = Boolean(mutation.Value),
            "internalNote" => account.InternalNote =
                OptionalText(mutation.Value, 2000),
            _ => throw new InvalidOperationException(
                "Field rekening tidak dapat diubah realtime.")
        };
        account.UpdatedAt = DateTime.UtcNow;
        account.UpdatedBy =
            ActorId(principal) ?? account.UpdatedBy;
        account.Version++;
        AddAudit(
            principal,
            "AUTOSAVE",
            PermissionResources.PartnerBankAccount,
            account.Id,
            $"memperbarui field {mutation.Field} pada rekening {account.Code}.",
            isSensitive: true);
        await db.SaveChangesAsync();
        return Success(account.Version, value);
    }

    private async Task<string?> UniqueBankReferenceAsync(
        Guid bankId,
        string? referenceCode)
    {
        if (referenceCode is not null &&
            await db.Banks.AsNoTracking().AnyAsync(x =>
                x.Id != bankId &&
                !x.IsDeleted &&
                x.ReferenceCode == referenceCode))
        {
            throw new InvalidOperationException(
                "Reference code Bank sudah digunakan.");
        }
        return referenceCode;
    }

    private async Task<string?> UniquePaymentTermReferenceAsync(
        Guid paymentTermId,
        string? referenceCode)
    {
        if (referenceCode is not null &&
            await db.PaymentTerms.AsNoTracking().AnyAsync(x =>
                x.Id != paymentTermId &&
                !x.IsDeleted &&
                x.ReferenceCode == referenceCode))
        {
            throw new InvalidOperationException(
                "Reference code Payment Term sudah digunakan.");
        }
        return referenceCode;
    }

    private async Task<string?> UniqueBusinessPartnerGroupReferenceAsync(
        Guid groupId,
        string? referenceCode)
    {
        if (referenceCode is not null &&
            await db.BusinessPartnerGroups.AsNoTracking().AnyAsync(x =>
                x.Id != groupId &&
                !x.IsDeleted &&
                x.ReferenceCode == referenceCode))
        {
            throw new InvalidOperationException(
                "Reference code Business Partner Group sudah digunakan.");
        }
        return referenceCode;
    }

    private async Task<string?> UniqueHolidayCalendarReferenceAsync(
        Guid eventId,
        string? referenceCode)
    {
        if (referenceCode is not null &&
            await db.HolidayCalendarEvents.AsNoTracking().AnyAsync(x =>
                x.Id != eventId &&
                !x.IsDeleted &&
                x.ReferenceCode == referenceCode))
        {
            throw new InvalidOperationException(
                "Reference code Holiday Calendar sudah digunakan.");
        }
        return referenceCode;
    }

    private async Task<string?> UniquePartnerBankReferenceAsync(
        Guid accountId,
        string? referenceCode)
    {
        if (referenceCode is not null &&
            await db.PartnerBankAccounts.AsNoTracking().AnyAsync(x =>
                x.Id != accountId &&
                !x.IsDeleted &&
                x.ReferenceCode == referenceCode))
        {
            throw new InvalidOperationException(
                "Reference code rekening sudah digunakan.");
        }
        return referenceCode;
    }

    private static string? ValidateSwift(string? value)
    {
        if (value is null)
        {
            return null;
        }
        var normalized = value.ToUpperInvariant();
        if (normalized.Length is not (8 or 11) ||
            normalized.Any(character =>
                !char.IsAsciiLetterOrDigit(character)))
        {
            throw new InvalidOperationException(
                "SWIFT/BIC wajib 8 atau 11 karakter alfanumerik.");
        }
        return normalized;
    }

    private static string? ValidateWebsite(string? value)
    {
        if (value is null)
        {
            return null;
        }
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException(
                "Website harus URL HTTP/HTTPS absolut.");
        }
        return value;
    }

    private async Task<RealtimeMutationResult> UpdateRoleAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var role = await db.Roles.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (role is null) return Failure("Role tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(role.Version, mutation, out var conflict)) return conflict;

        object? value;
        var securityChanged = false;
        if (mutation.Field.StartsWith("permission.", StringComparison.Ordinal))
        {
            var parts = mutation.Field.Split('.', 3);
            if (parts.Length != 3 ||
                !PermissionResources.All.Contains(parts[1]) ||
                !PermissionActions.All.Contains(parts[2]))
            {
                throw new InvalidOperationException("Permission tidak valid.");
            }

            var allowed = Boolean(mutation.Value);
            var permission = await db.RolePermissions.SingleOrDefaultAsync(x =>
                x.RoleId == role.Id &&
                x.Resource == parts[1] &&
                x.Action == parts[2]);
            if (permission is null)
            {
                db.RolePermissions.Add(new RolePermission
                {
                    RoleId = role.Id,
                    Resource = parts[1],
                    Action = parts[2],
                    IsAllowed = allowed
                });
            }
            else
            {
                permission.IsAllowed = allowed;
            }
            value = allowed;
            securityChanged = true;
        }
        else if (mutation.Field.StartsWith("fieldAccess.", StringComparison.Ordinal))
        {
            var parts = mutation.Field.Split('.', 3);
            if (parts.Length != 3 || !Guid.TryParse(parts[1], out var fieldId))
            {
                throw new InvalidOperationException("Field access tidak valid.");
            }
            var definition = await db.FieldDefinitions.SingleOrDefaultAsync(
                x => x.Id == fieldId && x.IsActive);
            if (definition is null)
            {
                throw new InvalidOperationException("Field definition tidak ditemukan.");
            }
            var access = await db.RoleFieldAccesses.SingleOrDefaultAsync(x =>
                x.RoleId == role.Id && x.FieldDefinitionId == fieldId);
            if (access is null)
            {
                access = new RoleFieldAccess
                {
                    RoleId = role.Id,
                    FieldDefinitionId = fieldId
                };
                db.RoleFieldAccesses.Add(access);
            }
            value = parts[2] switch
            {
                "tableVisible" => access.TableVisible = Boolean(mutation.Value),
                "tableOrder" => access.TableOrder = Integer(mutation.Value, 0, 999),
                "formVisible" => access.FormVisible = Boolean(mutation.Value),
                "formOrder" => access.FormOrder = Integer(mutation.Value, 0, 999),
                "isReadOnly" => access.IsReadOnly = Boolean(mutation.Value),
                "canViewUnmasked" => access.CanViewUnmasked =
                    definition.IsSensitive && Boolean(mutation.Value),
                _ => throw new InvalidOperationException("Properti field access tidak valid.")
            };
            if (!access.TableVisible) access.TableOrder = 0;
            if (!access.FormVisible) access.FormOrder = 0;
            access.UpdatedAt = DateTime.UtcNow;
            access.Version++;
            securityChanged = true;
        }
        else if (mutation.Field.StartsWith("user.", StringComparison.Ordinal))
        {
            var parts = mutation.Field.Split('.', 3);
            if (parts.Length != 3 ||
                parts[2] != "assigned" ||
                !Guid.TryParse(parts[1], out var userId))
            {
                throw new InvalidOperationException("User assignment tidak valid.");
            }

            var user = await db.Users.SingleOrDefaultAsync(
                x => x.Id == userId && !x.IsDeleted);
            if (user is null)
            {
                throw new InvalidOperationException("User tidak ditemukan.");
            }

            var assigned = await db.UserRoles.AnyAsync(
                x => x.UserId == user.Id && x.RoleId == role.Id);
            var shouldAssign = Boolean(mutation.Value);
            if (shouldAssign && !assigned)
            {
                db.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = user.Id,
                    RoleId = role.Id
                });
                await EnsureScopePoliciesAsync(user.Id, role.Id);
                if (!user.PrimaryRoleId.HasValue) user.PrimaryRoleId = role.Id;
            }
            else if (!shouldAssign && assigned)
            {
                if (user.IsBuiltinAdmin && user.PrimaryRoleId == role.Id)
                {
                    throw new InvalidOperationException(
                        "Primary role built-in administrator tidak dapat dilepas.");
                }
                var assignmentCount = await db.UserRoles.CountAsync(
                    x => x.UserId == user.Id);
                if (assignmentCount <= 1)
                {
                    throw new InvalidOperationException(
                        "User wajib memiliki minimal satu role.");
                }

                var assignment = await db.UserRoles.SingleAsync(
                    x => x.UserId == user.Id && x.RoleId == role.Id);
                db.UserRoles.Remove(assignment);
                var policies = await db.UserRoleScopePolicies
                    .Where(x => x.UserId == user.Id && x.RoleId == role.Id)
                    .ToListAsync();
                db.UserRoleScopePolicies.RemoveRange(policies);
                if (user.PrimaryRoleId == role.Id)
                {
                    user.PrimaryRoleId = await db.UserRoles
                        .Where(x => x.UserId == user.Id && x.RoleId != role.Id)
                        .Select(x => (Guid?)x.RoleId)
                        .FirstAsync();
                }
            }

            if (assigned != shouldAssign)
            {
                user.SecurityStamp = Guid.NewGuid().ToString();
                user.UpdatedAt = DateTime.UtcNow;
                user.Version++;
            }
            value = shouldAssign;
        }
        else
        {
            if (mutation.Field == "referenceCode" && OptionalText(mutation.Value, 100) is { Length: > 0 } referenceCode)
            {
                var normalizedReferenceCode = referenceCode.ToUpperInvariant();
                if (await db.Roles.AnyAsync(x => x.Id != role.Id && !x.IsDeleted &&
                        x.ReferenceCode != null && x.ReferenceCode.ToUpper() == normalizedReferenceCode))
                    return Failure("Kode referensi role sudah digunakan.", role.Version);
            }

            value = mutation.Field switch
            {
                "name" => role.Name = RequiredText(mutation.Value, "Nama role", 150),
                "referenceCode" => role.ReferenceCode = OptionalText(mutation.Value, 100),
                "description" => role.Description = OptionalText(mutation.Value, 500),
                "priority" => role.Priority = Integer(mutation.Value, 0, 999),
                "internalNote" => role.InternalNote = OptionalText(mutation.Value, 500),
                "isDefault" => role.IsDefault = Boolean(mutation.Value),
                _ => throw new InvalidOperationException("Field role tidak dapat diubah.")
            };
            if (mutation.Field == "name")
            {
                role.NormalizedName = role.Name!.ToUpperInvariant();
                securityChanged = true;
            }
            if (mutation.Field == "isDefault" && role.IsDefault)
            {
                await db.Roles.Where(x => x.Id != role.Id && x.IsDefault)
                    .ExecuteUpdateAsync(setters =>
                        setters.SetProperty(x => x.IsDefault, false));
            }
        }

        role.UpdatedAt = DateTime.UtcNow;
        role.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.Role, role.Id,
            $"memperbarui {mutation.Field} pada role {role.Name}.");
        await db.SaveChangesAsync();
        if (securityChanged)
        {
            await RefreshSecurityStampsAsync(
                await db.UserRoles.Where(x => x.RoleId == role.Id)
                    .Select(x => x.UserId).ToListAsync());
        }
        return Success(role.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateCurrencyAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var currency = await db.Currencies.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == mutation.EntityId &&
                !x.IsDeleted);
        if (currency is null)
        {
            return Failure(
                "Currency tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(currency.Version, mutation, out var conflict))
        {
            return conflict;
        }

        var referenceCode = currency.ReferenceCode;
        var currencyCode = currency.CurrencyCode;
        var isoCode = currency.IsoCode;
        var isoNumericCode = currency.IsoNumericCode;
        var name = currency.Name;
        var symbol = currency.Symbol;
        var minorUnitDigits = currency.MinorUnitDigits;
        var roundingIncrement = currency.RoundingIncrement;
        var symbolPosition = currency.SymbolPosition;
        var isIsoCurrency = currency.IsIsoCurrency;
        var isSalesEnabled = currency.IsSalesEnabled;
        var isPurchaseEnabled = currency.IsPurchaseEnabled;
        var isActive = currency.IsActive;
        var internalNote = currency.InternalNote;

        switch (mutation.Field)
        {
            case "referenceCode":
                referenceCode = OptionalText(mutation.Value, 100);
                break;
            case "currencyCode":
                currencyCode = RequiredText(
                        mutation.Value,
                        "Currency code",
                        10)
                    .ToUpperInvariant();
                break;
            case "isoCode":
                var selectedIso = IsoCurrencyCatalog.Find(
                    RequiredText(
                        mutation.Value,
                        "ISO Currency",
                        3));
                if (selectedIso is null)
                {
                    throw new InvalidOperationException(
                        "ISO Currency wajib dipilih dari katalog sistem.");
                }
                currencyCode = selectedIso.Code;
                isoCode = selectedIso.Code;
                isoNumericCode = selectedIso.NumericCode;
                minorUnitDigits = selectedIso.MinorUnitDigits;
                roundingIncrement = selectedIso.MinorUnitDigits == 0
                    ? 1m
                    : decimal.One /
                      (decimal)Math.Pow(10, selectedIso.MinorUnitDigits);
                isIsoCurrency = true;
                break;
            case "name":
                name = RequiredText(mutation.Value, "Nama Currency", 100);
                break;
            case "symbol":
                symbol = RequiredText(mutation.Value, "Simbol Currency", 20);
                break;
            case "minorUnitDigits":
                minorUnitDigits = Integer(mutation.Value, 0, 9);
                break;
            case "roundingIncrement":
                roundingIncrement = Decimal(
                    mutation.Value,
                    0.000000001m,
                    9999999999m);
                break;
            case "symbolPosition":
                symbolPosition = AllowedText(
                    mutation.Value,
                    CurrencySymbolPositions.All,
                    "Posisi simbol");
                break;
            case "isIsoCurrency":
                isIsoCurrency = Boolean(mutation.Value);
                if (!isIsoCurrency)
                {
                    isoCode = null;
                    isoNumericCode = null;
                }
                else if (isoCode is null)
                {
                    throw new InvalidOperationException(
                        "Pilih ISO Currency dari katalog untuk mengaktifkan mode ISO.");
                }
                break;
            case "isSalesEnabled":
                isSalesEnabled = Boolean(mutation.Value);
                break;
            case "isPurchaseEnabled":
                isPurchaseEnabled = Boolean(mutation.Value);
                break;
            case "isActive":
                isActive = Boolean(mutation.Value);
                break;
            case "internalNote":
                internalNote = OptionalText(mutation.Value, 1000);
                break;
            default:
                throw new InvalidOperationException(
                    "Field Currency tidak dapat diubah.");
        }

        var result = await currencyService.UpdateAsync(
            principal,
            new UpdateCurrencyCommand(
                currency.Id,
                currency.Version,
                referenceCode,
                currencyCode,
                isoCode,
                isoNumericCode,
                name,
                symbol,
                minorUnitDigits,
                roundingIncrement,
                symbolPosition,
                isIsoCurrency,
                isSalesEnabled,
                isPurchaseEnabled,
                isActive,
                internalNote));
        if (!result.Succeeded)
        {
            if (result.Error?.Contains(
                    "berubah",
                    StringComparison.OrdinalIgnoreCase) == true)
            {
                var latestVersion = await db.Currencies.AsNoTracking()
                    .Where(x => x.Id == currency.Id)
                    .Select(x => x.Version)
                    .SingleAsync();
                return new RealtimeMutationResult(
                    false,
                    true,
                    result.Error,
                    latestVersion,
                    null);
            }
            return Failure(
                result.Error ?? "Perubahan Currency ditolak.",
                currency.Version);
        }

        var updated = await db.Currencies.AsNoTracking()
            .SingleAsync(x => x.Id == currency.Id);
        object? value = mutation.Field switch
        {
            "referenceCode" => updated.ReferenceCode,
            "currencyCode" => updated.CurrencyCode,
            "isoCode" => updated.IsoCode,
            "name" => updated.Name,
            "symbol" => updated.Symbol,
            "minorUnitDigits" => updated.MinorUnitDigits,
            "roundingIncrement" => updated.RoundingIncrement,
            "symbolPosition" => updated.SymbolPosition,
            "isIsoCurrency" => updated.IsIsoCurrency,
            "isSalesEnabled" => updated.IsSalesEnabled,
            "isPurchaseEnabled" => updated.IsPurchaseEnabled,
            "isActive" => updated.IsActive,
            "internalNote" => updated.InternalNote,
            _ => null
        };
        return Success(updated.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdatePriceListAsync(
        ClaimsPrincipal principal,
        string kind,
        RealtimeMutation mutation)
    {
        if (kind == PriceListKinds.Sales)
        {
            var header = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x =>
                    x.Id == mutation.EntityId &&
                    !x.IsDeleted);
            if (header is not null)
            {
                if (Conflict(
                        header.Version,
                        mutation,
                        out var headerConflict))
                {
                    return headerConflict;
                }
                var referenceCode = header.ReferenceCode;
                var name = header.Name;
                var currencyId = header.CurrencyId;
                var branchId = header.BranchId;
                var taxInclusive = header.TaxInclusive;
                var isActive = header.IsActive;
                var internalNote = header.InternalNote;
                switch (mutation.Field)
                {
                    case "referenceCode":
                        referenceCode = OptionalText(mutation.Value, 100);
                        break;
                    case "name":
                        name = RequiredText(
                            mutation.Value,
                            "Nama Sales Price List",
                            150);
                        break;
                    case "currencyId":
                        currencyId = OptionalGuid(mutation.Value) ??
                            throw new InvalidOperationException(
                                "Currency wajib dipilih.");
                        break;
                    case "branchId":
                        branchId = OptionalGuid(mutation.Value);
                        break;
                    case "taxInclusive":
                        taxInclusive = Boolean(mutation.Value);
                        break;
                    case "isActive":
                        isActive = Boolean(mutation.Value);
                        break;
                    case "internalNote":
                        internalNote = OptionalText(mutation.Value, 1000);
                        break;
                    default:
                        throw new InvalidOperationException(
                            "Field Sales Price List tidak dapat diubah.");
                }
                var result = await priceListService.UpdateAsync(
                    principal,
                    new UpdatePriceListCommand(
                        kind,
                        header.Id,
                        header.Version,
                        referenceCode,
                        name,
                        currencyId,
                        branchId,
                        taxInclusive,
                        isActive,
                        internalNote));
                return await PriceListResultAsync(
                    result,
                    kind,
                    mutation,
                    header.Version);
            }

            var version = await db.SalesPriceListVersions.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
            if (version is not null)
            {
                if (Conflict(
                        version.Version,
                        mutation,
                        out var versionConflict))
                {
                    return versionConflict;
                }
                var validFrom = version.ValidFrom;
                var validTo = version.ValidTo;
                switch (mutation.Field)
                {
                    case "version.validFrom":
                        validFrom = Date(mutation.Value, "Valid From");
                        break;
                    case "version.validTo":
                        validTo = Date(mutation.Value, "Valid To");
                        break;
                    default:
                        throw new InvalidOperationException(
                            "Field version Sales Price List tidak dapat diubah.");
                }
                var result = await priceListService.UpdateVersionAsync(
                    principal,
                    new UpdatePriceListVersionCommand(
                        kind,
                        version.Id,
                        version.Version,
                        validFrom,
                        validTo));
                return await PriceListResultAsync(
                    result,
                    kind,
                    mutation,
                    version.Version);
            }

            var item = await db.SalesPriceListItems.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
            if (item is null)
            {
                return Failure(
                    "Sales Price List, version, atau item tidak ditemukan.",
                    mutation.BaseVersion);
            }
            if (Conflict(item.Version, mutation, out var itemConflict))
            {
                return itemConflict;
            }
            var minimumQuantity = item.MinimumQuantity;
            var unitPrice = item.UnitPrice;
            var itemNote = item.InternalNote;
            switch (mutation.Field)
            {
                case "item.minimumQuantity":
                    minimumQuantity = Decimal(
                        mutation.Value,
                        0,
                        9999999999999m);
                    break;
                case "item.unitPrice":
                    unitPrice = Decimal(
                        mutation.Value,
                        0.000001m,
                        9999999999999m);
                    break;
                case "item.internalNote":
                    itemNote = OptionalText(mutation.Value, 1000);
                    break;
                default:
                    throw new InvalidOperationException(
                        "Field item Sales Price List tidak dapat diubah.");
            }
            var itemResult = await priceListService.UpdateItemAsync(
                principal,
                new UpdatePriceListItemCommand(
                    kind,
                    item.Id,
                    item.Version,
                    minimumQuantity,
                    unitPrice,
                    itemNote,
                    item.UnitPrice == 0 &&
                    mutation.Field != "item.unitPrice"));
            return await PriceListResultAsync(
                itemResult,
                kind,
                mutation,
                item.Version);
        }

        var purchaseHeader = await db.PurchasePriceLists.AsNoTracking()
            .SingleOrDefaultAsync(x =>
                x.Id == mutation.EntityId &&
                !x.IsDeleted);
        if (purchaseHeader is not null)
        {
            if (Conflict(
                    purchaseHeader.Version,
                    mutation,
                    out var headerConflict))
            {
                return headerConflict;
            }
            var referenceCode = purchaseHeader.ReferenceCode;
            var name = purchaseHeader.Name;
            var currencyId = purchaseHeader.CurrencyId;
            var branchId = purchaseHeader.BranchId;
            var taxInclusive = purchaseHeader.TaxInclusive;
            var isActive = purchaseHeader.IsActive;
            var internalNote = purchaseHeader.InternalNote;
            switch (mutation.Field)
            {
                case "referenceCode":
                    referenceCode = OptionalText(mutation.Value, 100);
                    break;
                case "name":
                    name = RequiredText(
                        mutation.Value,
                        "Nama Purchase Price List",
                        150);
                    break;
                case "currencyId":
                    currencyId = OptionalGuid(mutation.Value) ??
                        throw new InvalidOperationException(
                            "Currency wajib dipilih.");
                    break;
                case "branchId":
                    branchId = OptionalGuid(mutation.Value);
                    break;
                case "taxInclusive":
                    taxInclusive = Boolean(mutation.Value);
                    break;
                case "isActive":
                    isActive = Boolean(mutation.Value);
                    break;
                case "internalNote":
                    internalNote = OptionalText(mutation.Value, 1000);
                    break;
                default:
                    throw new InvalidOperationException(
                        "Field Purchase Price List tidak dapat diubah.");
            }
            var result = await priceListService.UpdateAsync(
                principal,
                new UpdatePriceListCommand(
                    kind,
                    purchaseHeader.Id,
                    purchaseHeader.Version,
                    referenceCode,
                    name,
                    currencyId,
                    branchId,
                    taxInclusive,
                    isActive,
                    internalNote));
            return await PriceListResultAsync(
                result,
                kind,
                mutation,
                purchaseHeader.Version);
        }

        var purchaseVersion = await db.PurchasePriceListVersions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
        if (purchaseVersion is not null)
        {
            if (Conflict(
                    purchaseVersion.Version,
                    mutation,
                    out var versionConflict))
            {
                return versionConflict;
            }
            var validFrom = purchaseVersion.ValidFrom;
            var validTo = purchaseVersion.ValidTo;
            switch (mutation.Field)
            {
                case "version.validFrom":
                    validFrom = Date(mutation.Value, "Valid From");
                    break;
                case "version.validTo":
                    validTo = Date(mutation.Value, "Valid To");
                    break;
                default:
                    throw new InvalidOperationException(
                        "Field version Purchase Price List tidak dapat diubah.");
            }
            var result = await priceListService.UpdateVersionAsync(
                principal,
                new UpdatePriceListVersionCommand(
                    kind,
                    purchaseVersion.Id,
                    purchaseVersion.Version,
                    validFrom,
                    validTo));
            return await PriceListResultAsync(
                result,
                kind,
                mutation,
                purchaseVersion.Version);
        }

        var purchaseItem = await db.PurchasePriceListItems.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == mutation.EntityId);
        if (purchaseItem is null)
        {
            return Failure(
                "Purchase Price List, version, atau item tidak ditemukan.",
                mutation.BaseVersion);
        }
        if (Conflict(
                purchaseItem.Version,
                mutation,
                out var purchaseItemConflict))
        {
            return purchaseItemConflict;
        }
        var purchaseMinimum = purchaseItem.MinimumQuantity;
        var purchaseUnitPrice = purchaseItem.UnitPrice;
        var purchaseNote = purchaseItem.InternalNote;
        switch (mutation.Field)
        {
            case "item.minimumQuantity":
                purchaseMinimum = Decimal(
                    mutation.Value,
                    0,
                    9999999999999m);
                break;
            case "item.unitPrice":
                purchaseUnitPrice = Decimal(
                    mutation.Value,
                    0.000001m,
                    9999999999999m);
                break;
            case "item.internalNote":
                purchaseNote = OptionalText(mutation.Value, 1000);
                break;
            default:
                throw new InvalidOperationException(
                    "Field item Purchase Price List tidak dapat diubah.");
        }
        var purchaseItemResult = await priceListService.UpdateItemAsync(
            principal,
            new UpdatePriceListItemCommand(
                kind,
                purchaseItem.Id,
                purchaseItem.Version,
                purchaseMinimum,
                purchaseUnitPrice,
                purchaseNote,
                purchaseItem.UnitPrice == 0 &&
                mutation.Field != "item.unitPrice"));
        return await PriceListResultAsync(
            purchaseItemResult,
            kind,
            mutation,
            purchaseItem.Version);
    }

    private async Task<RealtimeMutationResult> PriceListResultAsync(
        MasterMutationResult result,
        string kind,
        RealtimeMutation mutation,
        long previousVersion)
    {
        if (!result.Succeeded)
        {
            if (result.Error?.Contains(
                    "berubah",
                    StringComparison.OrdinalIgnoreCase) == true)
            {
                var latestVersion = await PriceListEntityVersionAsync(
                    kind,
                    mutation.EntityId);
                return new RealtimeMutationResult(
                    false,
                    true,
                    result.Error,
                    latestVersion ?? previousVersion,
                    null);
            }
            return Failure(
                result.Error ?? "Perubahan Price List ditolak.",
                previousVersion);
        }
        var value = await PriceListFieldValueAsync(
            kind,
            mutation.EntityId,
            mutation.Field);
        return Success(result.Version ?? previousVersion, value);
    }

    private async Task<long?> PriceListEntityVersionAsync(
        string kind,
        Guid entityId)
    {
        if (kind == PriceListKinds.Sales)
        {
            return await db.SalesPriceLists.AsNoTracking()
                    .Where(x => x.Id == entityId)
                    .Select(x => (long?)x.Version)
                    .SingleOrDefaultAsync() ??
                await db.SalesPriceListVersions.AsNoTracking()
                    .Where(x => x.Id == entityId)
                    .Select(x => (long?)x.Version)
                    .SingleOrDefaultAsync() ??
                await db.SalesPriceListItems.AsNoTracking()
                    .Where(x => x.Id == entityId)
                    .Select(x => (long?)x.Version)
                    .SingleOrDefaultAsync();
        }
        return await db.PurchasePriceLists.AsNoTracking()
                .Where(x => x.Id == entityId)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync() ??
            await db.PurchasePriceListVersions.AsNoTracking()
                .Where(x => x.Id == entityId)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync() ??
            await db.PurchasePriceListItems.AsNoTracking()
                .Where(x => x.Id == entityId)
                .Select(x => (long?)x.Version)
                .SingleOrDefaultAsync();
    }

    private async Task<object?> PriceListFieldValueAsync(
        string kind,
        Guid entityId,
        string field)
    {
        if (kind == PriceListKinds.Sales)
        {
            var header = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == entityId);
            if (header is not null)
            {
                return field switch
                {
                    "referenceCode" => header.ReferenceCode,
                    "name" => header.Name,
                    "currencyId" => header.CurrencyId,
                    "branchId" => header.BranchId,
                    "taxInclusive" => header.TaxInclusive,
                    "isActive" => header.IsActive,
                    "internalNote" => header.InternalNote,
                    _ => null
                };
            }
            var version = await db.SalesPriceListVersions.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == entityId);
            if (version is not null)
            {
                return field switch
                {
                    "version.validFrom" =>
                        version.ValidFrom.ToString("yyyy-MM-dd"),
                    "version.validTo" =>
                        version.ValidTo.ToString("yyyy-MM-dd"),
                    _ => null
                };
            }
            var item = await db.SalesPriceListItems.AsNoTracking()
                .SingleAsync(x => x.Id == entityId);
            return field switch
            {
                "item.minimumQuantity" => item.MinimumQuantity,
                "item.unitPrice" => item.UnitPrice,
                "item.internalNote" => item.InternalNote,
                _ => null
            };
        }

        var purchaseHeader = await db.PurchasePriceLists.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == entityId);
        if (purchaseHeader is not null)
        {
            return field switch
            {
                "referenceCode" => purchaseHeader.ReferenceCode,
                "name" => purchaseHeader.Name,
                "currencyId" => purchaseHeader.CurrencyId,
                "branchId" => purchaseHeader.BranchId,
                "taxInclusive" => purchaseHeader.TaxInclusive,
                "isActive" => purchaseHeader.IsActive,
                "internalNote" => purchaseHeader.InternalNote,
                _ => null
            };
        }
        var purchaseVersion = await db.PurchasePriceListVersions.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == entityId);
        if (purchaseVersion is not null)
        {
            return field switch
            {
                "version.validFrom" =>
                    purchaseVersion.ValidFrom.ToString("yyyy-MM-dd"),
                "version.validTo" =>
                    purchaseVersion.ValidTo.ToString("yyyy-MM-dd"),
                _ => null
            };
        }
        var purchaseItem = await db.PurchasePriceListItems.AsNoTracking()
            .SingleAsync(x => x.Id == entityId);
        return field switch
        {
            "item.minimumQuantity" => purchaseItem.MinimumQuantity,
            "item.unitPrice" => purchaseItem.UnitPrice,
            "item.internalNote" => purchaseItem.InternalNote,
            _ => null
        };
    }

    private async Task<RealtimeMutationResult> UpdateUserAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var user = await db.Users.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId && !x.IsDeleted);
        if (user is null) return Failure("User tidak ditemukan.", mutation.BaseVersion);
        if (user.IsBuiltinAdmin && ActorId(principal) != user.Id)
        {
            return Failure("Built-in administrator hanya dapat mengubah profilnya sendiri.", user.Version);
        }
        if (Conflict(user.Version, mutation, out var conflict)) return conflict;

        object? value;
        var securityChanged = false;
        if (mutation.Field.StartsWith("role.", StringComparison.Ordinal))
        {
            if (!Guid.TryParse(mutation.Field["role.".Length..], out var roleId))
            {
                throw new InvalidOperationException("Role tidak valid.");
            }
            var role = await db.Roles.SingleOrDefaultAsync(
                x => x.Id == roleId && !x.IsDeleted);
            if (role is null) throw new InvalidOperationException("Role tidak ditemukan.");
            var assigned = await db.UserRoles.AnyAsync(
                x => x.UserId == user.Id && x.RoleId == roleId);
            var shouldAssign = Boolean(mutation.Value);
            if (user.IsBuiltinAdmin && assigned && !shouldAssign &&
                user.PrimaryRoleId == roleId)
            {
                throw new InvalidOperationException(
                    "Primary role built-in administrator tidak dapat dilepas.");
            }
            if (shouldAssign && !assigned)
            {
                db.UserRoles.Add(new IdentityUserRole<Guid>
                {
                    UserId = user.Id,
                    RoleId = roleId
                });
                await EnsureScopePoliciesAsync(user.Id, roleId);
            }
            else if (!shouldAssign && assigned)
            {
                var assignmentCount = await db.UserRoles.CountAsync(
                    x => x.UserId == user.Id);
                if (assignmentCount <= 1)
                {
                    throw new InvalidOperationException("User wajib memiliki minimal satu role.");
                }
                var assignment = await db.UserRoles.SingleAsync(
                    x => x.UserId == user.Id && x.RoleId == roleId);
                db.UserRoles.Remove(assignment);
                var policies = await db.UserRoleScopePolicies
                    .Where(x => x.UserId == user.Id && x.RoleId == roleId)
                    .ToListAsync();
                db.UserRoleScopePolicies.RemoveRange(policies);
                if (user.PrimaryRoleId == roleId)
                {
                    user.PrimaryRoleId = await db.UserRoles
                        .Where(x => x.UserId == user.Id && x.RoleId != roleId)
                        .Select(x => (Guid?)x.RoleId)
                        .FirstAsync();
                }
            }
            value = shouldAssign;
            securityChanged = true;
        }
        else if (mutation.Field.StartsWith("scope.", StringComparison.Ordinal))
        {
            value = await UpdateScopeAsync(user.Id, mutation);
            securityChanged = true;
        }
        else
        {
            if (user.IsBuiltinAdmin && mutation.Field == "primaryRoleId" &&
                OptionalGuid(mutation.Value) != user.PrimaryRoleId)
            {
                throw new InvalidOperationException(
                    "Primary role built-in administrator tidak dapat diubah.");
            }
            value = mutation.Field switch
            {
                "username" => SetUsername(user, mutation.Value),
                "email" => SetEmail(user, mutation.Value),
                "fullName" => user.FullName = RequiredText(mutation.Value, "Nama lengkap", 200),
                "phone" => user.PhoneNumber = OptionalText(mutation.Value, 50),
                "status" => user.Status = user.IsBuiltinAdmin
                    ? UserStatuses.Active
                    : AllowedText(mutation.Value, UserStatuses.All, "Status"),
                "preferredLanguage" => user.PreferredLanguage = OptionalText(mutation.Value, 10),
                "preferredTimezone" => user.PreferredTimezone = OptionalText(mutation.Value, 50),
                "internalNote" => user.InternalNote = OptionalText(mutation.Value, 500),
                "mustChangePassword" => user.MustChangePassword = Boolean(mutation.Value),
                "defaultCompanyId" => user.DefaultCompanyId = OptionalGuid(mutation.Value),
                "defaultBranchId" => user.DefaultBranchId = OptionalGuid(mutation.Value),
                "defaultWarehouseId" => user.DefaultWarehouseId = OptionalGuid(mutation.Value),
                "primaryRoleId" => await SetPrimaryRoleAsync(user, mutation.Value),
                _ => throw new InvalidOperationException("Field user tidak dapat diubah.")
            };
            securityChanged = mutation.Field is
                "username" or "email" or "status" or "primaryRoleId";
        }

        if (mutation.Field is "defaultCompanyId" or "defaultBranchId" or "defaultWarehouseId")
            user.DefaultCompanyId = await UserTransactionDefaultPolicy.ValidateAsync(
                db, user.DefaultCompanyId, user.DefaultBranchId, user.DefaultWarehouseId);

        if (securityChanged) user.SecurityStamp = Guid.NewGuid().ToString();
        user.UpdatedAt = DateTime.UtcNow;
        user.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.User, user.Id,
            $"memperbarui {mutation.Field} pada user {user.FullName}.");
        await db.SaveChangesAsync();
        return Success(user.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateSettingAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var setting = await db.SystemSettings.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (setting is null) return Failure("Setting tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(setting.Version, mutation, out var conflict)) return conflict;
        if (mutation.Field != "value")
        {
            return Failure("Hanya nilai setting yang dapat diubah.", setting.Version);
        }

        var value = OptionalText(mutation.Value, 4000);
        ValidateSettingValue(setting.DataType, value);
        if (setting.SettingKey == SOPDB.Attachments.AttachmentPolicyOptions.MaximumFileMbKey &&
            !SOPDB.Attachments.AttachmentPolicyOptions.ValidMaximumFileMb(value))
        {
            throw new InvalidOperationException("Ukuran maksimum per attachment harus antara 1 dan 25 MB.");
        }
        if (setting.SettingKey == SOPDB.Presence.PresenceService.RadiusKey &&
            !SOPDB.Presence.PresenceService.ValidRadius(value))
        {
            throw new InvalidOperationException("Radius absensi harus bilangan bulat positif.");
        }
        if (setting.SettingKey == UiPreferenceService.ListPageSizeKey &&
            (!int.TryParse(value, out var pageSize) ||
             pageSize < UiPreferenceService.MinimumListPageSize ||
             pageSize > UiPreferenceService.MaximumListPageSize))
        {
            throw new InvalidOperationException(
                $"Jumlah baris per halaman harus antara {UiPreferenceService.MinimumListPageSize} dan {UiPreferenceService.MaximumListPageSize}.");
        }
        setting.Value = value;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedBy = ActorId(principal);
        setting.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.Setting, setting.Id,
            $"memperbarui {setting.SettingKey}.");
        await db.SaveChangesAsync();
        return Success(setting.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateCodeSequenceAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var sequence = await db.CodeSequences.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (sequence is null) return Failure("Master sequence tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(sequence.Version, mutation, out var conflict)) return conflict;

        object value = mutation.Field switch
        {
            "prefix" => sequence.Prefix = Prefix(mutation.Value),
            "numericLength" => sequence.NumericLength = Integer(mutation.Value, 2, 10),
            _ => throw new InvalidOperationException("Field sequence tidak dapat diubah.")
        };
        sequence.UpdatedAt = DateTime.UtcNow;
        sequence.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.Setting, sequence.Id,
            $"memperbarui sequence master {sequence.EntityType}.");
        await db.SaveChangesAsync();
        return Success(sequence.Version, value);
    }

    private async Task<RealtimeMutationResult> UpdateTransactionSequenceAsync(
        ClaimsPrincipal principal,
        RealtimeMutation mutation)
    {
        var sequence = await db.TransactionSequences.SingleOrDefaultAsync(
            x => x.Id == mutation.EntityId);
        if (sequence is null) return Failure("Transaction sequence tidak ditemukan.", mutation.BaseVersion);
        if (Conflict(sequence.Version, mutation, out var conflict)) return conflict;

        object value = mutation.Field switch
        {
            "prefix" => sequence.Prefix = Prefix(mutation.Value),
            "numericLength" => sequence.NumericLength = Integer(mutation.Value, 2, 10),
            _ => throw new InvalidOperationException("Field sequence tidak dapat diubah.")
        };
        sequence.UpdatedAt = DateTime.UtcNow;
        sequence.Version++;
        AddAudit(principal, "AUTOSAVE", PermissionResources.Setting, sequence.Id,
            $"memperbarui sequence transaksi {sequence.DocumentType}.");
        await db.SaveChangesAsync();
        return Success(sequence.Version, value);
    }

    private async Task<object> UpdateScopeAsync(
        Guid userId,
        RealtimeMutation mutation)
    {
        var parts = mutation.Field.Split('.');
        if (parts.Length < 4 ||
            !Guid.TryParse(parts[1], out var roleId) ||
            !ScopeDimensions.All.Contains(parts[2]))
        {
            throw new InvalidOperationException("Scope tidak valid.");
        }
        if (!await db.UserRoles.AnyAsync(
                x => x.UserId == userId && x.RoleId == roleId))
        {
            throw new InvalidOperationException("Role belum ditugaskan kepada user.");
        }

        var policy = await db.UserRoleScopePolicies.SingleOrDefaultAsync(x =>
            x.UserId == userId &&
            x.RoleId == roleId &&
            x.DimensionType == parts[2]);
        if (policy is null)
        {
            policy = new UserRoleScopePolicy
            {
                UserId = userId,
                RoleId = roleId,
                DimensionType = parts[2]
            };
            db.UserRoleScopePolicies.Add(policy);
        }

        if (parts[3] == "mode")
        {
            var allowedModes = parts[2] == ScopeDimensions.Ownership
                ? ScopeModes.Values
                : new[] { ScopeModes.None, ScopeModes.All, ScopeModes.Selected };
            var mode = AllowedText(mutation.Value, allowedModes, "Mode scope");
            policy.ScopeMode = mode;
            policy.UpdatedAt = DateTime.UtcNow;
            policy.Version++;
            if (mode != ScopeModes.Selected)
            {
                var values = await db.UserRoleScopeValues
                    .Where(x => x.ScopePolicyId == policy.Id)
                    .ToListAsync();
                db.UserRoleScopeValues.RemoveRange(values);
            }
            return mode;
        }

        if (parts.Length == 5 && parts[3] == "value" &&
            Guid.TryParse(parts[4], out var scopeId))
        {
            if (!await ScopeExistsAsync(parts[2], scopeId))
            {
                throw new InvalidOperationException(
                    "Nilai scope tidak ditemukan pada master terkait.");
            }
            if (policy.ScopeMode != ScopeModes.Selected)
            {
                throw new InvalidOperationException(
                    "Pilih mode SELECTED sebelum menentukan nilai scope.");
            }
            var selected = Boolean(mutation.Value);
            var existing = await db.UserRoleScopeValues.SingleOrDefaultAsync(x =>
                x.ScopePolicyId == policy.Id && x.ScopeId == scopeId);
            if (selected && existing is null)
            {
                db.UserRoleScopeValues.Add(new UserRoleScopeValue
                {
                    ScopePolicyId = policy.Id,
                    ScopeId = scopeId
                });
            }
            else if (!selected && existing is not null)
            {
                db.UserRoleScopeValues.Remove(existing);
            }
            return selected;
        }

        throw new InvalidOperationException("Field scope tidak valid.");
    }

    private Task<bool> ScopeExistsAsync(string dimension, Guid scopeId)
        => dimension switch
        {
            ScopeDimensions.Branch => db.Branches.AnyAsync(
                x => x.Id == scopeId && x.IsActive),
            ScopeDimensions.Warehouse => db.Warehouses.AnyAsync(
                x => x.Id == scopeId && x.IsActive),
            ScopeDimensions.Department => db.Departments.AnyAsync(
                x => x.Id == scopeId && x.IsActive),
            _ => Task.FromResult(false)
        };

    private async Task EnsureScopePoliciesAsync(Guid userId, Guid roleId)
    {
        foreach (var dimension in ScopeDimensions.All)
        {
            if (!await db.UserRoleScopePolicies.AnyAsync(x =>
                    x.UserId == userId &&
                    x.RoleId == roleId &&
                    x.DimensionType == dimension))
            {
                db.UserRoleScopePolicies.Add(new UserRoleScopePolicy
                {
                    UserId = userId,
                    RoleId = roleId,
                    DimensionType = dimension,
                    ScopeMode = ScopeModes.None
                });
            }
        }
    }

    private async Task<Guid?> SetPrimaryRoleAsync(
        ApplicationUser user,
        JsonElement element)
    {
        var roleId = OptionalGuid(element) ??
            throw new InvalidOperationException("Primary role wajib dipilih.");
        if (!await db.UserRoles.AnyAsync(
                x => x.UserId == user.Id && x.RoleId == roleId))
        {
            throw new InvalidOperationException(
                "Primary role harus termasuk role yang ditugaskan.");
        }
        user.PrimaryRoleId = roleId;
        return roleId;
    }

    private static string SetUsername(
        ApplicationUser user,
        JsonElement element)
    {
        var value = RequiredText(element, "Username", 100);
        if (value.Any(x => !char.IsLetterOrDigit(x) && x is not '.' and not '_' and not '-'))
        {
            throw new InvalidOperationException("Format username tidak valid.");
        }
        user.UserName = value;
        user.NormalizedUserName = value.ToUpperInvariant();
        return value;
    }

    private static string SetEmail(
        ApplicationUser user,
        JsonElement element)
    {
        var value = RequiredText(element, "Email", 254);
        if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
                .IsValid(value))
        {
            throw new InvalidOperationException("Format email tidak valid.");
        }
        user.Email = value;
        user.NormalizedEmail = value.ToUpperInvariant();
        user.EmailCanonical = EmailCanonicalizer.Canonicalize(value);
        return value;
    }

    private async Task RefreshSecurityStampsAsync(IReadOnlyCollection<Guid> userIds)
    {
        if (userIds.Count == 0) return;
        var users = await db.Users.Where(x => userIds.Contains(x.Id)).ToListAsync();
        foreach (var user in users)
        {
            user.SecurityStamp = Guid.NewGuid().ToString();
            user.UpdatedAt = DateTime.UtcNow;
            user.Version++;
        }
        await db.SaveChangesAsync();
    }

    private void AddAudit(
        ClaimsPrincipal principal,
        string action,
        string resource,
        Guid entityId,
        string summary,
        bool isSensitive = false,
        object? before = null,
        object? after = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            ActorUserId = ActorId(principal),
            ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "System",
            Action = action,
            Resource = resource,
            EntityId = entityId.ToString(),
            Summary = summary,
            BeforeJson = SerializeAuditValue(before),
            AfterJson = SerializeAuditValue(after),
            IsSensitive = isSensitive
        });
    }

    private static string? SerializeAuditValue(object? value) => value is null
        ? null
        : JsonSerializer.Serialize(
            value,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static bool Conflict(
        long currentVersion,
        RealtimeMutation mutation,
        out RealtimeMutationResult result)
    {
        if (mutation.BaseVersion > 0 && mutation.BaseVersion != currentVersion)
        {
            result = new RealtimeMutationResult(
                false, true,
                "Data telah berubah di sesi lain. Muat ulang snapshot terbaru.",
                currentVersion, null);
            return true;
        }
        result = default!;
        return false;
    }

    private static RealtimeMutationResult Success(long version, object? value)
        => new(true, false, null, version, value);

    private static RealtimeMutationResult Failure(string error, long version)
        => new(false, false, error, version, null);

    private static bool RequiresFieldAccessCheck(
        string permissionResource,
        RealtimeMutation mutation) =>
        (permissionResource is PermissionResources.Company or
            PermissionResources.Role or
            PermissionResources.User or
            PermissionResources.Setting or
            PermissionResources.Branch or
            PermissionResources.Warehouse or
            PermissionResources.Department or
            PermissionResources.BusinessPartner or
            PermissionResources.Product or
            PermissionResources.PaymentMethod or
            PermissionResources.Position or
            PermissionResources.Currency or
            PermissionResources.SalesPriceList or
            PermissionResources.PurchasePriceList or
            PermissionResources.BusinessPartnerGroup or
            PermissionResources.HolidayCalendar or
            PermissionResources.Bank or
            PermissionResources.PartnerBankAccount or
            PermissionResources.PaymentTerm or
            PermissionResources.Payment or
            PermissionResources.Task or
            PermissionResources.Purchasing or
            PermissionResources.Inventory or
            PermissionResources.Opportunity or
            PermissionResources.Quotation or
            PermissionResources.SalesOrder or
            PermissionResources.SalesInvoice or
            PermissionResources.GeneralJournal or
            PermissionResources.CustomField or
            PermissionResources.FormConfiguration or
            PermissionResources.Workflow or
            PermissionResources.TaxCode or
            PermissionResources.FiscalPeriod) &&
        !mutation.Field.StartsWith("permission.", StringComparison.Ordinal) &&
        !mutation.Field.StartsWith("fieldAccess.", StringComparison.Ordinal) &&
        !mutation.Field.StartsWith("scope.", StringComparison.Ordinal);

    private static string FieldAccessKey(string resource, string field)
    {
        if (resource == PermissionResources.Purchasing &&
            TryParsePurchasingLineField(
                field,
                out _,
                out var lineField))
        {
            return lineField;
        }

        return field;
    }

    private static bool TryParsePurchasingLineField(
        string field,
        out Guid lineId,
        out string lineField)
    {
        lineId = Guid.Empty;
        lineField = string.Empty;
        var parts = field.Split('.', 3);
        if (parts.Length != 3 ||
            parts[0] != "line" ||
            !Guid.TryParse(parts[1], out lineId) ||
            string.IsNullOrWhiteSpace(parts[2]))
        {
            return false;
        }

        lineField = parts[2];
        return true;
    }

    private static Guid? ActorId(ClaimsPrincipal principal)
        => Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var value)
            ? value
            : null;

    private static string RequiredText(
        JsonElement element,
        string label,
        int maxLength)
    {
        var value = element.ValueKind == JsonValueKind.String
            ? element.GetString()?.Trim()
            : null;
        if (string.IsNullOrWhiteSpace(value))
            throw new InvalidOperationException($"{label} wajib diisi.");
        if (value.Length > maxLength)
            throw new InvalidOperationException($"{label} maksimal {maxLength} karakter.");
        return value;
    }

    private static string? OptionalText(JsonElement element, int maxLength)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;
        var value = element.ValueKind == JsonValueKind.String
            ? element.GetString()?.Trim()
            : element.ToString().Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (value.Length > maxLength)
            throw new InvalidOperationException($"Nilai maksimal {maxLength} karakter.");
        return value;
    }

    private static string AllowedText(
        JsonElement element,
        IReadOnlyCollection<string> allowed,
        string label)
    {
        var value = RequiredText(element, label, 50);
        if (!allowed.Contains(value))
            throw new InvalidOperationException($"{label} tidak valid.");
        return value;
    }

    private static bool Boolean(JsonElement element)
        => element.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when bool.TryParse(element.GetString(), out var value) => value,
            _ => throw new InvalidOperationException("Nilai boolean tidak valid.")
        };

    private static int Integer(JsonElement element, int min, int max)
    {
        var parsed = element.ValueKind == JsonValueKind.Number
            ? element.GetInt32()
            : int.TryParse(element.GetString(), out var value)
                ? value
                : throw new InvalidOperationException("Nilai angka tidak valid.");
        if (parsed < min || parsed > max)
            throw new InvalidOperationException($"Nilai harus antara {min} dan {max}.");
        return parsed;
    }

    private static decimal Decimal(
        JsonElement element,
        decimal min,
        decimal max)
    {
        var parsed = element.ValueKind == JsonValueKind.Number
            ? element.GetDecimal()
            : decimal.TryParse(
                element.GetString(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out var value)
                ? value
                : throw new InvalidOperationException(
                    "Nilai decimal tidak valid.");
        if (parsed < min || parsed > max)
        {
            throw new InvalidOperationException(
                $"Nilai harus antara {min} dan {max}.");
        }
        return parsed;
    }

    private static DateOnly Date(JsonElement element, string label)
    {
        var value = element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
        if (!DateOnly.TryParseExact(
                value,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed))
        {
            throw new InvalidOperationException(
                $"{label} wajib berupa tanggal valid.");
        }
        return parsed;
    }

    private async Task<DateTime?> OptionalDateTimeAsync(JsonElement element, string label)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;
        var value = element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTime.TryParse(
                value,
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind,
                out var parsed))
        {
            throw new InvalidOperationException($"{label} tidak valid.");
        }
        return await BusinessDateClock.CompanyToUtcAsync(db, parsed);
    }

    private static Guid? OptionalGuid(JsonElement element)
    {
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return null;
        var value = element.GetString();
        return string.IsNullOrWhiteSpace(value)
            ? null
            : Guid.TryParse(value, out var parsed)
                ? parsed
                : throw new InvalidOperationException("ID referensi tidak valid.");
    }

    private static Guid RequiredGuid(JsonElement element, string label) =>
        OptionalGuid(element) ??
        throw new InvalidOperationException($"{label} wajib dipilih.");

    private static string Prefix(JsonElement element)
    {
        var value = RequiredText(element, "Prefix", 20).ToUpperInvariant();
        if (value.Any(x => !char.IsLetterOrDigit(x) && x is not '-' and not '_'))
        {
            throw new InvalidOperationException(
                "Prefix hanya boleh berisi huruf, angka, strip, dan underscore.");
        }
        return value;
    }

    private static string? DigitsOnly(string? value)
        => string.IsNullOrWhiteSpace(value)
            ? null
            : new string(value.Where(char.IsDigit).ToArray());

    private static void ValidateSettingValue(string dataType, string? value)
    {
        if (!SettingValueRules.Validate(dataType, value, out var error))
            throw new InvalidOperationException(error);
    }
}
