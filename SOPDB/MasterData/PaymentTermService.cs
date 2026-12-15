using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class PaymentTermService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : IPaymentTermService
{
    public async Task<MasterMutationResult> CreateAsync(
        ClaimsPrincipal principal,
        CreatePaymentTermCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionActions.Create))
        {
            return Failure(
                "Tidak memiliki akses membuat Payment Term.");
        }
        if (!ActorId(principal).HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        NormalizedHeader header;
        NormalizedLine initialLine;
        try
        {
            header = Normalize(command);
            initialLine = NormalizeLine(
                100m,
                command.InitialDueBasis,
                command.InitialDueDays,
                command.InitialDayOfMonth,
                command.InitialLineDescription);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }
        var duplicate = await DuplicateHeaderAsync(
            header.ReferenceCode,
            null,
            cancellationToken);
        if (duplicate is not null)
        {
            return Failure(duplicate);
        }

        var actorId = ActorId(principal)!.Value;
        var now = DateTime.UtcNow;
        var term = new PaymentTerm
        {
            Code = await codeService.NextCodeAsync(
                PermissionResources.PaymentTerm,
                "PTM",
                4),
            ReferenceCode = header.ReferenceCode,
            Name = header.Name,
            AppliesTo = header.AppliesTo,
            BusinessDayAdjustment =
                header.BusinessDayAdjustment,
            Description = header.Description,
            IsActive = true,
            InternalNote = header.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId,
            UpdatedAt = now,
            UpdatedBy = actorId
        };
        var line = new PaymentTermLine
        {
            PaymentTermId = term.Id,
            SequenceNo = 1,
            Percentage = initialLine.Percentage,
            DueBasis = initialLine.DueBasis,
            DueDays = initialLine.DueDays,
            DayOfMonth = initialLine.DayOfMonth,
            Description = initialLine.Description,
            CreatedAt = now,
            CreatedBy = actorId,
            UpdatedAt = now,
            UpdatedBy = actorId
        };

        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        db.PaymentTerms.Add(term);
        db.PaymentTermLines.Add(line);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Kode atau Reference Code Payment Term sudah digunakan.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.PaymentTerm,
            term.Id.ToString(),
            $"membuat Payment Term {term.Code} dengan installment awal 100%.",
            after: new
            {
                Header = Snapshot(term),
                InitialLine = Snapshot(line)
            },
            cancellationToken: cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return Success(term.Id, term.Code, term.Version);
    }

    public async Task<MasterMutationResult> CreateLineAsync(
        ClaimsPrincipal principal,
        CreatePaymentTermLineCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return Failure(
                "Tidak memiliki akses mengubah Payment Term.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        var term = await db.PaymentTerms.SingleOrDefaultAsync(
            x => x.Id == command.PaymentTermId &&
                 !x.IsDeleted,
            cancellationToken);
        if (term is null)
        {
            return Failure("Payment Term tidak ditemukan.");
        }
        if (term.Version != command.ExpectedPaymentTermVersion)
        {
            return Failure(
                $"Payment Term sudah berubah. Version saat ini {term.Version}.");
        }
        if (term.IsActive)
        {
            return Failure(
                "Nonaktifkan Payment Term sebelum menambah installment.");
        }

        NormalizedLine normalized;
        try
        {
            normalized = NormalizeLine(
                command.Percentage,
                command.DueBasis,
                command.DueDays,
                command.DayOfMonth,
                command.Description);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var currentTotal = await db.PaymentTermLines
            .Where(x => x.PaymentTermId == term.Id)
            .SumAsync(x => (decimal?)x.Percentage, cancellationToken) ?? 0m;
        if (currentTotal + normalized.Percentage > 100m)
        {
            return Failure(
                $"Total installment tidak boleh melebihi 100%. Total saat ini {currentTotal:0.####}%.");
        }
        // Sequence numbers identify historical installments and are never reused.
        var sequence = (await db.PaymentTermLines.IgnoreQueryFilters()
            .Where(x => x.PaymentTermId == term.Id)
            .MaxAsync(
                x => (int?)x.SequenceNo,
                cancellationToken) ?? 0) + 1;
        var now = DateTime.UtcNow;
        var line = new PaymentTermLine
        {
            PaymentTermId = term.Id,
            SequenceNo = sequence,
            Percentage = normalized.Percentage,
            DueBasis = normalized.DueBasis,
            DueDays = normalized.DueDays,
            DayOfMonth = normalized.DayOfMonth,
            Description = normalized.Description,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        term.UpdatedAt = now;
        term.UpdatedBy = actorId.Value;
        term.Version++;
        db.PaymentTermLines.Add(line);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure(
                "Sequence installment sudah digunakan atau data tidak valid.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE_LINE",
            PermissionResources.PaymentTerm,
            term.Id.ToString(),
            $"menambah installment {sequence} pada {term.Code}.",
            after: Snapshot(line),
            cancellationToken: cancellationToken);
        return Success(
            line.Id,
            $"{term.Code}-I{sequence:00}",
            line.Version);
    }

    public async Task<MasterMutationResult> DeleteLineAsync(
        ClaimsPrincipal principal,
        DeletePaymentTermLineCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return Failure(
                "Tidak memiliki akses mengubah Payment Term.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        var line = await db.PaymentTermLines.SingleOrDefaultAsync(
            x => x.Id == command.PaymentTermLineId,
            cancellationToken);
        if (line is null)
        {
            return Failure("Installment tidak ditemukan.");
        }
        if (line.Version != command.ExpectedLineVersion)
        {
            return Failure(
                $"Installment sudah berubah. Version saat ini {line.Version}.");
        }
        var term = await db.PaymentTerms.SingleOrDefaultAsync(
            x => x.Id == line.PaymentTermId &&
                 !x.IsDeleted,
            cancellationToken);
        if (term is null)
        {
            return Failure("Payment Term tidak ditemukan.");
        }
        if (term.IsActive)
        {
            return Failure(
                "Nonaktifkan Payment Term sebelum menghapus installment.");
        }

        var before = Snapshot(line);
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        line.IsDeleted = true;
        line.DeletedAt = DateTime.UtcNow;
        line.DeletedBy = actorId.Value;
        line.UpdatedAt = line.DeletedAt.Value;
        line.UpdatedBy = actorId.Value;
        line.Version++;
        term.UpdatedAt = line.DeletedAt.Value;
        term.UpdatedBy = actorId.Value;
        term.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE_LINE",
            PermissionResources.PaymentTerm,
            term.Id.ToString(),
            $"menghapus installment {line.SequenceNo} dari {term.Code}.",
            before,
            after: Snapshot(line),
            cancellationToken: cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return Success(term.Id, term.Code, term.Version);
    }

    public async Task<MasterMutationResult> SoftDeleteAsync(
        ClaimsPrincipal principal,
        Guid paymentTermId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
        {
            return Failure(
                "Tidak memiliki akses menghapus Payment Term.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        var term = await db.PaymentTerms.SingleOrDefaultAsync(
            x => x.Id == paymentTermId &&
                 !x.IsDeleted,
            cancellationToken);
        if (term is null)
        {
            return Failure("Payment Term tidak ditemukan.");
        }
        if (term.Version != expectedVersion)
        {
            return Failure(
                $"Payment Term sudah berubah. Version saat ini {term.Version}.");
        }

        var before = Snapshot(term);
        var now = DateTime.UtcNow;
        term.IsActive = false;
        term.IsDeleted = true;
        term.DeletedAt = now;
        term.DeletedBy = actorId.Value;
        term.UpdatedAt = now;
        term.UpdatedBy = actorId.Value;
        term.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "DELETE",
            PermissionResources.PaymentTerm,
            term.Id.ToString(),
            $"mengarsipkan Payment Term {term.Code}.",
            before,
            Snapshot(term),
            cancellationToken: cancellationToken);
        return Success(term.Id, term.Code, term.Version);
    }

    public async Task<PaymentScheduleResult> BuildScheduleAsync(
        PaymentScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!PaymentTermAppliesTo.All.Contains(request.DocumentKind))
        {
            return ScheduleFailure(
                request,
                "Jenis dokumen wajib Sales atau Purchase.");
        }
        if (request.DocumentKind == PaymentTermAppliesTo.Both)
        {
            return ScheduleFailure(
                request,
                "Jenis dokumen tidak boleh Both.");
        }
        if (request.InvoiceAmount < 0m)
        {
            return ScheduleFailure(
                request,
                "Nilai invoice tidak boleh negatif.");
        }
        if (request.MinorUnitDigits is < 0 or > 6)
        {
            return ScheduleFailure(
                request,
                "Minor unit digit wajib 0-6.");
        }

        var term = await db.PaymentTerms.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == request.PaymentTermId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (term is null)
        {
            return ScheduleFailure(
                request,
                "Payment Term aktif tidak ditemukan.");
        }
        if (!PaymentTermAppliesTo.Supports(
                term.AppliesTo,
                request.DocumentKind))
        {
            return ScheduleFailure(
                request,
                $"Payment Term {term.Code} tidak berlaku untuk {request.DocumentKind}.");
        }

        var lines = await db.PaymentTermLines.AsNoTracking()
            .Where(x => x.PaymentTermId == term.Id)
            .OrderBy(x => x.SequenceNo)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0 ||
            lines.Sum(x => x.Percentage) != 100m)
        {
            return ScheduleFailure(
                request,
                "Installment Payment Term wajib berjumlah tepat 100%.");
        }

        var installments =
            new List<PaymentScheduleInstallment>(lines.Count);
        var allocated = 0m;
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            decimal amount;
            if (index == lines.Count - 1)
            {
                amount = request.InvoiceAmount - allocated;
            }
            else
            {
                amount = Math.Round(
                    request.InvoiceAmount *
                    line.Percentage / 100m,
                    request.MinorUnitDigits,
                    MidpointRounding.AwayFromZero);
                allocated += amount;
            }

            DateOnly dueDate;
            try
            {
                dueDate = CalculateDueDate(
                    request.InvoiceDate,
                    line);
                dueDate = AdjustBusinessDay(
                    dueDate,
                    request.NonBusinessDates);
            }
            catch (Exception exception)
                when (exception is
                    ArgumentOutOfRangeException or
                    InvalidOperationException)
            {
                return ScheduleFailure(
                    request,
                    exception.Message);
            }
            installments.Add(new PaymentScheduleInstallment(
                line.SequenceNo,
                line.Percentage,
                line.DueBasis,
                line.DueDays,
                line.DayOfMonth,
                dueDate,
                amount,
                line.Description));
        }

        return new PaymentScheduleResult(
            true,
            term.Id,
            term.Code,
            term.AppliesTo,
            term.BusinessDayAdjustment,
            request.InvoiceAmount,
            installments,
            null);
    }

    private async Task<string?> DuplicateHeaderAsync(
        string? referenceCode,
        Guid? excludedId,
        CancellationToken cancellationToken)
    {
        if (referenceCode is not null &&
            await db.PaymentTerms.AsNoTracking().AnyAsync(
                x => x.Id != excludedId &&
                     !x.IsDeleted &&
                     x.ReferenceCode == referenceCode,
                cancellationToken))
        {
            return "Reference Code Payment Term sudah digunakan.";
        }
        return null;
    }

    private Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.PaymentTerm,
            action);

    private static DateOnly CalculateDueDate(
        DateOnly invoiceDate,
        PaymentTermLine line)
    {
        var baseDate = line.DueBasis switch
        {
            PaymentTermDueBases.InvoiceDate => invoiceDate,
            PaymentTermDueBases.EndOfMonth =>
                new DateOnly(
                    invoiceDate.Year,
                    invoiceDate.Month,
                    DateTime.DaysInMonth(
                        invoiceDate.Year,
                        invoiceDate.Month)),
            PaymentTermDueBases.NextMonthDay =>
                NextMonthDay(
                    invoiceDate,
                    line.DayOfMonth!.Value),
            _ => throw new InvalidOperationException(
                "Due basis tidak valid.")
        };
        return baseDate.AddDays(line.DueDays);
    }

    private static DateOnly NextMonthDay(
        DateOnly invoiceDate,
        int dayOfMonth)
    {
        var firstOfNextMonth = invoiceDate.Month == 12
            ? new DateOnly(invoiceDate.Year + 1, 1, 1)
            : new DateOnly(
                invoiceDate.Year,
                invoiceDate.Month + 1,
                1);
        return new DateOnly(
            firstOfNextMonth.Year,
            firstOfNextMonth.Month,
            Math.Min(
                dayOfMonth,
                DateTime.DaysInMonth(
                    firstOfNextMonth.Year,
                    firstOfNextMonth.Month)));
    }

    private static DateOnly AdjustBusinessDay(
        DateOnly value,
        IReadOnlySet<DateOnly>? nonBusinessDates)
    {
        var result = value;
        for (var attempt = 0; attempt < 366; attempt++)
        {
            if (result.DayOfWeek is not
                    DayOfWeek.Saturday and not
                    DayOfWeek.Sunday &&
                !(nonBusinessDates?.Contains(result) ?? false))
            {
                return result;
            }
            result = result.AddDays(1);
        }
        throw new InvalidOperationException(
            "Business-day calendar tidak memiliki hari kerja dalam 366 hari.");
    }

    internal static NormalizedLine NormalizeLine(
        decimal percentage,
        string dueBasis,
        int dueDays,
        int? dayOfMonth,
        string? description)
    {
        if (percentage <= 0m ||
            percentage > 100m ||
            decimal.Round(percentage, 4) != percentage)
        {
            throw new InvalidOperationException(
                "Percentage wajib lebih dari 0 sampai 100 dengan maksimum 4 decimal.");
        }
        var normalizedBasis = Required(
            dueBasis,
            "Due basis",
            30);
        if (!PaymentTermDueBases.All.Contains(normalizedBasis))
        {
            throw new InvalidOperationException(
                "Due basis tidak valid.");
        }
        if (dueDays is < 0 or > 3650)
        {
            throw new InvalidOperationException(
                "Due days wajib 0-3650.");
        }
        if (normalizedBasis == PaymentTermDueBases.NextMonthDay)
        {
            if (dayOfMonth is < 1 or > 31)
            {
                throw new InvalidOperationException(
                    "Day of month wajib 1-31 untuk NextMonthDay.");
            }
        }
        else
        {
            dayOfMonth = null;
        }

        return new NormalizedLine(
            percentage,
            normalizedBasis,
            dueDays,
            dayOfMonth,
            Optional(description, 255));
    }

    private static NormalizedHeader Normalize(
        CreatePaymentTermCommand command)
    {
        var appliesTo = Required(
            command.AppliesTo,
            "Applies to",
            20);
        if (!PaymentTermAppliesTo.All.Contains(appliesTo))
        {
            throw new InvalidOperationException(
                "Applies to tidak valid.");
        }
        var adjustment = Required(
            command.BusinessDayAdjustment,
            "Business day adjustment",
            30);
        if (!PaymentTermBusinessDayAdjustments.All.Contains(
                adjustment))
        {
            throw new InvalidOperationException(
                "Business day adjustment tidak valid.");
        }
        return new NormalizedHeader(
            Optional(command.ReferenceCode, 100),
            Required(command.Name, "Nama", 150),
            appliesTo,
            adjustment,
            Optional(command.Description, 2000),
            Optional(command.InternalNote, 2000));
    }

    private static string Required(
        string? value,
        string label,
        int maximumLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException(
                $"{label} wajib diisi.");
        }
        if (normalized.Length > maximumLength)
        {
            throw new InvalidOperationException(
                $"{label} maksimum {maximumLength} karakter.");
        }
        return normalized;
    }

    private static string? Optional(
        string? value,
        int maximumLength)
    {
        var normalized = value?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return null;
        }
        if (normalized.Length > maximumLength)
        {
            throw new InvalidOperationException(
                $"Nilai maksimum {maximumLength} karakter.");
        }
        return normalized;
    }

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static object Snapshot(PaymentTerm term) => new
    {
        term.Id,
        term.Code,
        term.ReferenceCode,
        term.Name,
        term.AppliesTo,
        term.BusinessDayAdjustment,
        term.Description,
        term.IsActive,
        term.InternalNote,
        term.IsDeleted,
        term.Version
    };

    private static object Snapshot(PaymentTermLine line) => new
    {
        line.IsDeleted,
        line.DeletedAt,
        line.DeletedBy,
        line.Id,
        line.PaymentTermId,
        line.SequenceNo,
        line.Percentage,
        line.DueBasis,
        line.DueDays,
        line.DayOfMonth,
        line.Description,
        line.Version
    };

    private static MasterMutationResult Success(
        Guid id,
        string code,
        long version) =>
        new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);

    private static PaymentScheduleResult ScheduleFailure(
        PaymentScheduleRequest request,
        string error) =>
        new(
            false,
            request.PaymentTermId,
            null,
            null,
            null,
            request.InvoiceAmount,
            [],
            error);

    internal sealed record NormalizedLine(
        decimal Percentage,
        string DueBasis,
        int DueDays,
        int? DayOfMonth,
        string? Description);

    private sealed record NormalizedHeader(
        string? ReferenceCode,
        string Name,
        string AppliesTo,
        string BusinessDayAdjustment,
        string? Description,
        string? InternalNote);
}
