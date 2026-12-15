using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Sales;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Sales;

public sealed class QuotationService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit,
    SOPDB.Workflow.DocumentWorkflowBridge? workflows = null) : IQuotationService
{
    public const string QuotationDocumentType = "QUOTATION";
    public const string DiscountApprovalSettingKey =
        "sales.quotation_discount_approval_percent";

    public async Task<QuotationResult> CreateAsync(
        CreateQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses membuat Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var idempotencyKey = Clean(command.IdempotencyKey, 100);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
        {
            var existing = await db.Quotations.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.CreatedBy == actorId.Value &&
                         x.IdempotencyKey == idempotencyKey,
                    cancellationToken);
            if (existing is not null)
            {
                return QuotationResult.Success(
                    existing.Id,
                    existing.Number,
                    existing.Version);
            }
        }

        NormalizedCreate normalized;
        try
        {
            normalized = await NormalizeCreateAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return QuotationResult.Failure(exception.Message);
        }

        var now = DateTime.UtcNow;
        var quotation = new Quotation
        {
            OpportunityId = normalized.OpportunityId,
            CustomerId = normalized.CustomerId,
            CurrencyId = normalized.CurrencyId,
            CreatedBy = actorId.Value,
            SalesPriceListId = normalized.SalesPriceListId,
            PaymentTermId = normalized.PaymentTermId,
            Number = await numberService.NextAsync(
                QuotationDocumentType,
                "QT",
                4),
            Status = QuotationStatuses.Draft,
            RevisionNumber = 1,
            QuotationDate = normalized.QuotationDate,
            ValidUntil = normalized.ValidUntil,
            ExchangeRate = normalized.ExchangeRate,
            Notes = normalized.Notes,
            TermsAndConditions = normalized.TermsAndConditions,
            IdempotencyKey = idempotencyKey,
            CustomData = "{}",
            CreatedAt = now,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.Quotations.Add(quotation);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"membuat Quotation {quotation.Number} dengan sumber {normalized.OpportunityId}.",
            after: Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> AddLineAsync(
        AddQuotationLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses mengubah Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.Draft)
        {
            return QuotationResult.Failure(
                "Line hanya dapat ditambah saat Quotation Draft.");
        }

        NormalizedLine normalized;
        try
        {
            normalized = await NormalizeLineAsync(
                quotation,
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return QuotationResult.Failure(exception.Message);
        }

        var before = Snapshot(quotation);
        var nextLine = await db.QuotationLines
            .Where(x => x.QuotationId == quotation.Id)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var (discount, tax, total) = await CalculateLineAmountsAsync(quotation, normalized, cancellationToken);
        var threshold = await DiscountApprovalThresholdAsync(cancellationToken);
        var line = new QuotationLine
        {
            QuotationId = quotation.Id,
            ProductId = normalized.Product.Id,
            UnitOfMeasureId = normalized.UnitOfMeasureId,
            LineNumber = nextLine + 1,
            Description = normalized.Product.Name,
            Quantity = normalized.Quantity,
            BaseUnitPrice = normalized.BaseUnitPrice,
            UnitPrice = normalized.BaseUnitPrice,
            DiscountPercent = normalized.DiscountPercent,
            DiscountAmount = discount,
            DiscountRequiresApproval =
                normalized.DiscountPercent > threshold,
            TaxPercent = normalized.TaxPercent,
            TaxAmount = tax,
            LineTotal = total,
            IsAlternative = normalized.IsAlternative,
            AlternativeGroupKey = normalized.AlternativeGroupKey,
            AcceptedQuantity = 0m
        };
        db.QuotationLines.Add(line);
        await RecalculateAsync(quotation, cancellationToken);
        quotation.RequiresApproval =
            quotation.RequiresApproval || line.DiscountRequiresApproval;
        if (line.DiscountRequiresApproval)
        {
            quotation.ApprovalReason =
                $"Diskon line {line.LineNumber} {line.DiscountPercent:N2}% melebihi batas {threshold:N2}%.";
        }
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "ADD_LINE",
            PermissionResources.Quotation,
            line.Id.ToString(),
            $"menambah line {line.LineNumber} pada Quotation {quotation.Number}.",
            before,
            new
            {
                Quotation = Snapshot(quotation),
                Line = Snapshot(line)
            },
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> UpdateLineAsync(UpdateQuotationLineCommand command,
        ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return QuotationResult.Failure("Tidak memiliki akses mengubah Quotation.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return QuotationResult.Failure("Identitas actor tidak valid.");
        var quotation = await LoadAsync(command.QuotationId, cancellationToken);
        if (quotation is null) return QuotationResult.Failure("Quotation tidak ditemukan.");
        if (quotation.Version != command.BaseVersion) return VersionConflict(quotation);
        if (quotation.Status != QuotationStatuses.Draft)
            return QuotationResult.Failure("Line hanya dapat diedit saat Quotation Draft.");
        var line = await db.QuotationLines.SingleOrDefaultAsync(
            x => x.Id == command.LineId && x.QuotationId == quotation.Id, cancellationToken);
        if (line is null) return QuotationResult.Failure("Line Quotation tidak ditemukan.");
        NormalizedLine normalized;
        try
        {
            normalized = await NormalizeLineAsync(quotation, new AddQuotationLineCommand(quotation.Id,
                command.ProductId, command.UnitOfMeasureId, command.Quantity, command.DiscountPercent,
                command.TaxPercent, command.IsAlternative, command.AlternativeGroupKey, command.BaseVersion), cancellationToken);
        }
        catch (InvalidOperationException exception) { return QuotationResult.Failure(exception.Message); }
        var before = new { Quotation = Snapshot(quotation), Line = Snapshot(line) };
        var (discount, tax, total) = await CalculateLineAmountsAsync(quotation, normalized, cancellationToken);
        line.ProductId = normalized.Product.Id; line.UnitOfMeasureId = normalized.UnitOfMeasureId;
        line.Description = normalized.Product.Name; line.Quantity = normalized.Quantity;
        line.BaseUnitPrice = line.UnitPrice = normalized.BaseUnitPrice;
        line.DiscountPercent = normalized.DiscountPercent;
        line.DiscountAmount = discount;
        line.DiscountRequiresApproval = line.DiscountPercent > await DiscountApprovalThresholdAsync(cancellationToken);
        line.TaxPercent = normalized.TaxPercent;
        line.TaxAmount = tax;
        line.LineTotal = total;
        line.IsAlternative = normalized.IsAlternative; line.AlternativeGroupKey = normalized.AlternativeGroupKey;
        line.Version++;
        await RecalculateAsync(quotation, cancellationToken);
        quotation.ApprovalReason = quotation.RequiresApproval ? "Line discount exceeds the approval threshold." : null;
        Touch(quotation, actor.Value);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "UPDATE_LINE", PermissionResources.Quotation, quotation.Id.ToString(),
            $"mengubah line {line.LineNumber} pada Quotation {quotation.Number}.", before,
            new { Quotation = Snapshot(quotation), Line = Snapshot(line) }, cancellationToken: cancellationToken);
        return QuotationResult.Success(quotation.Id, quotation.Number, quotation.Version);
    }

    public async Task<QuotationResult> UpdateDetailsAsync(
        UpdateQuotationDetailsCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses mengubah Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.Draft)
        {
            return QuotationResult.Failure(
                "Detail hanya dapat diedit saat Quotation Draft.");
        }

        NormalizedUpdate normalized;
        try
        {
            normalized = await NormalizeUpdateAsync(
                quotation,
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return QuotationResult.Failure(exception.Message);
        }

        var before = Snapshot(quotation);
        quotation.SalesPriceListId = normalized.SalesPriceListId;
        quotation.PaymentTermId = normalized.PaymentTermId;
        quotation.QuotationDate = normalized.QuotationDate;
        quotation.ValidUntil = normalized.ValidUntil;
        quotation.ExchangeRate = normalized.ExchangeRate;
        quotation.Notes = normalized.Notes;
        quotation.TermsAndConditions = normalized.TermsAndConditions;
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"mengubah detail Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> SubmitAsync(
        SubmitQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses submit Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.Draft)
        {
            return QuotationResult.Failure(
                "Hanya Quotation Draft yang dapat disubmit.");
        }
        if (!await db.QuotationLines.AnyAsync(
                x => x.QuotationId == quotation.Id,
                cancellationToken))
        {
            return QuotationResult.Failure(
                "Quotation wajib memiliki minimal satu line.");
        }

        var before = Snapshot(quotation);
        await RecalculateAsync(quotation, cancellationToken);
        quotation.SubmittedAt = DateTime.UtcNow;
        quotation.SubmittedBy = actorId.Value;
        if (quotation.RequiresApproval || workflows is not null && await workflows.HasConfigurationAsync(PermissionResources.Quotation, cancellationToken))
        {
            quotation.Status = QuotationStatuses.PendingApproval;
            quotation.RequiresApproval = true;
            quotation.ApprovalReason ??= "Configured approval workflow.";
        }
        else
        {
            quotation.Status = QuotationStatuses.Approved;
            quotation.ApprovedAt = DateTime.UtcNow;
            quotation.ApprovedBy = actorId.Value;
        }
        Touch(quotation, actorId.Value);
        if (quotation.Status == QuotationStatuses.PendingApproval && workflows is not null)
        {
            var workflowError = await workflows.StartAsync(PermissionResources.Quotation, quotation.Id, "quotation", quotation.Version,
                quotation.Number, quotation.GrandTotal, quotation.CreatedBy, principal, cancellationToken);
            if (workflowError is not null) return QuotationResult.Failure(workflowError);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "SUBMIT",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"submit Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> ApproveAsync(
        ApproveQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Approve))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses approve Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.PendingApproval)
        {
            return QuotationResult.Failure(
                "Hanya Quotation PendingApproval yang dapat diapprove.");
        }

        if (workflows is not null && await workflows.RequiresInboxAsync(PermissionResources.Quotation, quotation.Id, cancellationToken))
            return QuotationResult.Failure("Use the Approval Inbox for this document.");
        var before = Snapshot(quotation);
        quotation.Status = QuotationStatuses.Approved;
        quotation.ApprovedAt = DateTime.UtcNow;
        quotation.ApprovedBy = actorId.Value;
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "APPROVE",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"approve Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> RejectAsync(
        RejectQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Reject))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses reject Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.PendingApproval)
        {
            return QuotationResult.Failure(
                "Hanya Quotation PendingApproval yang dapat direject.");
        }
        var reason = Clean(command.Reason, 500);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return QuotationResult.Failure("Reason wajib diisi.");
        }

        if (workflows is not null && await workflows.RequiresInboxAsync(PermissionResources.Quotation, quotation.Id, cancellationToken))
            return QuotationResult.Failure("Use the Approval Inbox for this document.");
        var before = Snapshot(quotation);
        quotation.Status = QuotationStatuses.Rejected;
        quotation.RejectedAt = DateTime.UtcNow;
        quotation.RejectedBy = actorId.Value;
        quotation.ApprovalReason = reason;
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "REJECT",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"reject Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> CancelAsync(
        CancelQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Cancel))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses cancel Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status == QuotationStatuses.Accepted ||
            quotation.Status == QuotationStatuses.Cancelled ||
            quotation.Status == QuotationStatuses.Rejected)
        {
            return QuotationResult.Failure(
                "Quotation status final tidak dapat dicancel.");
        }
        var reason = Clean(command.Reason, 500);
        if (string.IsNullOrWhiteSpace(reason))
        {
            return QuotationResult.Failure("Reason wajib diisi.");
        }

        var before = Snapshot(quotation);
        quotation.Status = QuotationStatuses.Cancelled;
        quotation.CancelledAt = DateTime.UtcNow;
        quotation.CancelledBy = actorId.Value;
        quotation.ApprovalReason = reason;
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CANCEL",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"cancel Quotation {quotation.Number}.",
            before,
            Snapshot(quotation),
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    public async Task<QuotationResult> AcceptAsync(
        AcceptQuotationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return QuotationResult.Failure(
                "Tidak memiliki akses accept Quotation.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return QuotationResult.Failure("Identitas actor tidak valid.");
        }
        var quotation = await LoadAsync(
            command.QuotationId,
            cancellationToken);
        if (quotation is null)
        {
            return QuotationResult.Failure("Quotation tidak ditemukan.");
        }
        if (quotation.Version != command.BaseVersion)
        {
            return VersionConflict(quotation);
        }
        if (quotation.Status != QuotationStatuses.Approved &&
            quotation.Status != QuotationStatuses.Sent)
        {
            return QuotationResult.Failure(
                "Hanya Quotation Approved/Sent yang dapat diaccept.");
        }
        if (quotation.ValidUntil.Date < DateTime.UtcNow.Date)
        {
            return QuotationResult.Failure(
                "Quotation sudah expired.");
        }
        var lines = await db.QuotationLines
            .Where(x => x.QuotationId == quotation.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (lines.Count == 0)
        {
            return QuotationResult.Failure(
                "Quotation wajib memiliki line untuk accept.");
        }

        var acceptedAny = false;
        foreach (var line in lines)
        {
            var quantity = command.AcceptedQuantities.TryGetValue(
                line.Id,
                out var requested)
                ? requested
                : 0m;
            if (quantity < 0 || quantity > line.Quantity)
            {
                return QuotationResult.Failure(
                    $"Accepted quantity line {line.LineNumber} tidak valid.");
            }
            line.AcceptedQuantity = quantity;
            acceptedAny = acceptedAny || quantity > 0;
        }
        if (!acceptedAny)
        {
            return QuotationResult.Failure(
                "Minimal satu line harus diterima.");
        }

        var before = Snapshot(quotation);
        quotation.Status = QuotationStatuses.Accepted;
        quotation.AcceptedAt = DateTime.UtcNow;
        quotation.AcceptedBy = actorId.Value;
        Touch(quotation, actorId.Value);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "ACCEPT",
            PermissionResources.Quotation,
            quotation.Id.ToString(),
            $"accept Quotation {quotation.Number}.",
            before,
            new
            {
                Quotation = Snapshot(quotation),
                AcceptedLines = lines.Select(Snapshot).ToArray()
            },
            cancellationToken: cancellationToken);
        return QuotationResult.Success(
            quotation.Id,
            quotation.Number,
            quotation.Version);
    }

    private async Task<NormalizedCreate> NormalizeCreateAsync(
        CreateQuotationCommand command,
        CancellationToken cancellationToken)
    {
        var opportunity = await db.Opportunities.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.OpportunityId &&
                     !x.IsDeleted,
                cancellationToken);
        if (opportunity is null && command.OpportunityId != Guid.Empty)
        {
            throw new InvalidOperationException(
                "Opportunity tidak ditemukan.");
        }
        if (opportunity is not null && (opportunity.Status != OpportunityStatuses.Open ||
            opportunity.Stage == OpportunityStages.New))
        {
            throw new InvalidOperationException(
                "Quotation hanya dapat dibuat dari Opportunity Qualified/Open.");
        }
        var customer = await db.BusinessPartners.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == (opportunity == null ? command.CustomerId : opportunity.BusinessPartnerId) &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both"),
                cancellationToken);
        if (customer is null)
        {
            throw new InvalidOperationException(
                "Quotation membutuhkan pelanggan terdaftar aktif.");
        }
        var currencyId = opportunity?.CurrencyId ?? command.CurrencyId;
        if (!currencyId.HasValue || !await db.Currencies.AnyAsync(x => x.Id == currencyId && x.IsActive && !x.IsDeleted, cancellationToken))
            throw new InvalidOperationException("Currency aktif wajib dipilih.");
        if (command.ValidUntil.Date < command.QuotationDate.Date)
        {
            throw new InvalidOperationException(
                "Valid Until tidak boleh sebelum Quotation Date.");
        }
        if (command.ExchangeRate <= 0)
        {
            throw new InvalidOperationException(
                "Exchange Rate wajib lebih besar dari nol.");
        }
        Guid? salesPriceListId = null;
        if (command.SalesPriceListId.HasValue)
        {
            var priceList = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.SalesPriceListId.Value &&
                         x.CurrencyId == currencyId &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken);
            if (priceList is null)
            {
                throw new InvalidOperationException(
                    "Sales Price List wajib aktif dan memakai currency Opportunity.");
            }
            salesPriceListId = priceList.Id;
        }
        Guid? paymentTermId = null;
        if (command.PaymentTermId.HasValue)
        {
            var term = await db.PaymentTerms.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.PaymentTermId.Value &&
                         x.IsActive &&
                         !x.IsDeleted &&
                         (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                          x.AppliesTo == PaymentTermAppliesTo.Both),
                    cancellationToken);
            if (term is null)
            {
                throw new InvalidOperationException(
                    "Payment Term wajib aktif dan berlaku untuk Sales.");
            }
            paymentTermId = term.Id;
        }
        return new NormalizedCreate(
            opportunity?.Id, customer.Id, currencyId.Value,
            salesPriceListId,
            paymentTermId,
            BusinessDateClock.CalendarDateUtc(command.QuotationDate),
            BusinessDateClock.CalendarDateUtc(command.ValidUntil),
            command.ExchangeRate,
            Clean(command.Notes, 2000),
            Clean(command.TermsAndConditions, 4000));
    }

    private async Task<NormalizedUpdate> NormalizeUpdateAsync(
        Quotation quotation,
        UpdateQuotationDetailsCommand command,
        CancellationToken cancellationToken)
    {
        if (command.ValidUntil.Date < command.QuotationDate.Date)
        {
            throw new InvalidOperationException(
                "Valid Until tidak boleh sebelum Quotation Date.");
        }
        if (command.ExchangeRate <= 0)
        {
            throw new InvalidOperationException(
                "Exchange Rate wajib lebih besar dari nol.");
        }

        Guid? salesPriceListId = null;
        if (command.SalesPriceListId.HasValue)
        {
            var priceList = await db.SalesPriceLists.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.SalesPriceListId.Value &&
                         x.CurrencyId == quotation.CurrencyId &&
                         x.IsActive &&
                         !x.IsDeleted,
                    cancellationToken);
            if (priceList is null)
            {
                throw new InvalidOperationException(
                    "Sales Price List wajib aktif dan memakai currency Quotation.");
            }
            salesPriceListId = priceList.Id;
        }

        Guid? paymentTermId = null;
        if (command.PaymentTermId.HasValue)
        {
            var term = await db.PaymentTerms.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == command.PaymentTermId.Value &&
                         x.IsActive &&
                         !x.IsDeleted &&
                         (x.AppliesTo == PaymentTermAppliesTo.Sales ||
                          x.AppliesTo == PaymentTermAppliesTo.Both),
                    cancellationToken);
            if (term is null)
            {
                throw new InvalidOperationException(
                    "Payment Term wajib aktif dan berlaku untuk Sales.");
            }
            paymentTermId = term.Id;
        }

        return new NormalizedUpdate(
            salesPriceListId,
            paymentTermId,
            BusinessDateClock.CalendarDateUtc(command.QuotationDate),
            BusinessDateClock.CalendarDateUtc(command.ValidUntil),
            command.ExchangeRate,
            Clean(command.Notes, 2000),
            Clean(command.TermsAndConditions, 4000));
    }

    private async Task<NormalizedLine> NormalizeLineAsync(
        Quotation quotation,
        AddQuotationLineCommand command,
        CancellationToken cancellationToken)
    {
        if (command.Quantity <= 0)
        {
            throw new InvalidOperationException(
                "Quantity wajib lebih besar dari nol.");
        }
        if (command.DiscountPercent is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "Discount wajib 0 sampai 100%.");
        }
        if (command.TaxPercent is < 0 or > 100)
        {
            throw new InvalidOperationException(
                "Tax wajib 0 sampai 100%.");
        }
        var product = await db.Products.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.ProductId &&
                     x.IsActive &&
                     x.IsSellable,
                cancellationToken);
        if (product is null)
        {
            throw new InvalidOperationException(
                "Product wajib aktif dan sellable.");
        }
        Guid? unitOfMeasureId = command.UnitOfMeasureId;
        if (unitOfMeasureId.HasValue)
        {
            var uomValid = await db.ProductUoms.AsNoTracking()
                .AnyAsync(
                    x => x.ProductId == product.Id &&
                         x.UnitOfMeasureId == unitOfMeasureId.Value &&
                         x.IsActive &&
                         x.IsCurrent &&
                         x.IsSalesUom && db.UnitsOfMeasure.Any(uom => uom.Id == x.UnitOfMeasureId && uom.IsActive),
                    cancellationToken);
            if (!uomValid)
            {
                throw new InvalidOperationException(
                    "UOM wajib sales UOM aktif untuk product.");
            }
        }
        decimal baseUnitPrice;
        if (quotation.SalesPriceListId.HasValue)
        {
            if (!unitOfMeasureId.HasValue)
            {
                throw new InvalidOperationException(
                    "UOM wajib diisi jika Quotation memakai Sales Price List.");
            }
            baseUnitPrice = await ResolvePriceAsync(
                quotation.SalesPriceListId.Value,
                product.Id,
                unitOfMeasureId.Value,
                command.Quantity,
                DateOnly.FromDateTime(quotation.QuotationDate),
                cancellationToken);
        }
        else
        {
            baseUnitPrice = product.UnitPrice;
        }
        if (baseUnitPrice < 0)
        {
            throw new InvalidOperationException(
                "Base price product tidak valid.");
        }
        return new NormalizedLine(
            product,
            unitOfMeasureId,
            command.Quantity,
            baseUnitPrice,
            command.DiscountPercent,
            command.TaxPercent,
            command.IsAlternative,
            Clean(command.AlternativeGroupKey, 50));
    }

    private async Task<decimal> ResolvePriceAsync(
        Guid salesPriceListId,
        Guid productId,
        Guid unitOfMeasureId,
        decimal quantity,
        DateOnly documentDate,
        CancellationToken cancellationToken)
    {
        var version = await db.SalesPriceListVersions.AsNoTracking()
            .Where(x =>
                x.SalesPriceListId == salesPriceListId &&
                x.Status == PriceListVersionStatuses.Published &&
                x.ValidFrom <= documentDate &&
                x.ValidTo >= documentDate)
            .OrderByDescending(x => x.VersionNo)
            .FirstOrDefaultAsync(cancellationToken);
        if (version is null)
        {
            throw new InvalidOperationException(
                "Published Sales Price List version tidak ditemukan untuk tanggal quotation.");
        }
        var item = await db.SalesPriceListItems.AsNoTracking()
            .Where(x =>
                x.SalesPriceListVersionId == version.Id &&
                x.ProductId == productId &&
                x.UnitOfMeasureId == unitOfMeasureId &&
                x.MinimumQuantity <= quantity)
            .OrderByDescending(x => x.MinimumQuantity)
            .FirstOrDefaultAsync(cancellationToken);
        if (item is null)
        {
            throw new InvalidOperationException(
                "Base selling price tidak ditemukan di Sales Price List.");
        }
        return item.UnitPrice;
    }

    private async Task<(decimal Discount, decimal Tax, decimal Total)> CalculateLineAmountsAsync(
        Quotation quotation, NormalizedLine line, CancellationToken cancellationToken)
    {
        var digits = await db.Currencies.AsNoTracking().Where(currency => currency.Id == quotation.CurrencyId)
            .Select(currency => currency.MinorUnitDigits).SingleAsync(cancellationToken);
        decimal Round(decimal amount) => decimal.Round(amount, digits, MidpointRounding.AwayFromZero);
        var gross = Round(line.Quantity * line.BaseUnitPrice);
        var discount = Round(gross * line.DiscountPercent / 100m);
        var net = gross - discount;
        var tax = Round(net * line.TaxPercent / 100m);
        return (discount, tax, net + tax);
    }

    private async Task RecalculateAsync(
        Quotation quotation,
        CancellationToken cancellationToken)
    {
        var lines = await db.QuotationLines.AsNoTracking()
            .Where(x => x.QuotationId == quotation.Id)
            .ToListAsync(cancellationToken);
        foreach (var entry in db.ChangeTracker.Entries<QuotationLine>()
                     .Where(x => x.Entity.QuotationId == quotation.Id))
        {
            if (entry.State == EntityState.Deleted)
            {
                lines.RemoveAll(x => x.Id == entry.Entity.Id);
                continue;
            }
            lines.RemoveAll(x => x.Id == entry.Entity.Id);
            lines.Add(entry.Entity);
        }
        quotation.Subtotal = lines.Sum(x => x.LineTotal - x.TaxAmount);
        quotation.TaxAmount = lines.Sum(x => x.TaxAmount);
        quotation.RequiresApproval = lines.Any(x => x.DiscountRequiresApproval);
        quotation.GrandTotal =
            quotation.Subtotal - quotation.HeaderDiscountAmount +
            quotation.TaxAmount;
    }

    private async Task<decimal> DiscountApprovalThresholdAsync(
        CancellationToken cancellationToken)
    {
        var raw = await db.SystemSettings.AsNoTracking()
            .Where(x => x.SettingKey == DiscountApprovalSettingKey)
            .Select(x => x.Value)
            .SingleOrDefaultAsync(cancellationToken);
        return decimal.TryParse(raw, out var value) &&
               value is >= 0 and <= 100
            ? value
            : 10m;
    }

    private async Task<Quotation?> LoadAsync(
        Guid id,
        CancellationToken cancellationToken) =>
        await db.Quotations.SingleOrDefaultAsync(
            x => x.Id == id && !x.IsDeleted,
            cancellationToken);

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.Quotation,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static QuotationResult VersionConflict(Quotation quotation) =>
        QuotationResult.Failure(
            $"VERSION_CONFLICT: Quotation sudah berubah. Version saat ini {quotation.Version}.");

    private static void Touch(Quotation quotation, Guid actorId)
    {
        quotation.UpdatedAt = DateTime.UtcNow;
        quotation.UpdatedBy = actorId;
        quotation.Version++;
    }

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static object Snapshot(Quotation quotation) => new
    {
        quotation.Id,
        quotation.Number,
        quotation.OpportunityId,
        quotation.CustomerId,
        quotation.CurrencyId,
        quotation.SalesPriceListId,
        quotation.PaymentTermId,
        quotation.Status,
        quotation.RevisionNumber,
        quotation.QuotationDate,
        quotation.ValidUntil,
        quotation.ExchangeRate,
        quotation.Subtotal,
        quotation.HeaderDiscountAmount,
        quotation.TaxAmount,
        quotation.GrandTotal,
        quotation.RequiresApproval,
        quotation.ApprovalReason,
        quotation.Version
    };

    private static object Snapshot(QuotationLine line) => new
    {
        line.Id,
        line.QuotationId,
        line.ProductId,
        line.UnitOfMeasureId,
        line.LineNumber,
        line.Quantity,
        line.BaseUnitPrice,
        line.UnitPrice,
        line.DiscountPercent,
        line.DiscountAmount,
        line.DiscountRequiresApproval,
        line.TaxPercent,
        line.TaxAmount,
        line.LineTotal,
        line.IsAlternative,
        line.AlternativeGroupKey,
        line.AcceptedQuantity
    };

    private sealed record NormalizedCreate(
        Guid? OpportunityId, Guid CustomerId, Guid CurrencyId,
        Guid? SalesPriceListId,
        Guid? PaymentTermId,
        DateTime QuotationDate,
        DateTime ValidUntil,
        decimal ExchangeRate,
        string? Notes,
        string? TermsAndConditions);

    private sealed record NormalizedUpdate(
        Guid? SalesPriceListId,
        Guid? PaymentTermId,
        DateTime QuotationDate,
        DateTime ValidUntil,
        decimal ExchangeRate,
        string? Notes,
        string? TermsAndConditions);

    private sealed record NormalizedLine(
        Product Product,
        Guid? UnitOfMeasureId,
        decimal Quantity,
        decimal BaseUnitPrice,
        decimal DiscountPercent,
        decimal TaxPercent,
        bool IsAlternative,
        string? AlternativeGroupKey);
}
