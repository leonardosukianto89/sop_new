using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Core;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;
using SOPMODEL.Entities.Purchasing;
using SOPMODEL.Entities.Sales;

namespace SOPDB.Finance;

public sealed partial class PaymentService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    TransactionNumberService numberService,
    AuditService audit,
    SOPDB.Workflow.DocumentWorkflowBridge? workflows = null) : IPaymentService
{
    public const string PaymentMethodSequence = "PAYMENT_METHOD";
    public const string PaymentDocumentType = "PAYMENT";

    public async Task<PaymentResult> PostAsync(Guid paymentId, long baseVersion, ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionResources.Payment, PermissionActions.Post))
            return PaymentResult.Failure("Tidak memiliki akses posting Payment.");
        var payment = await FindPaymentForUpdateAsync(paymentId, cancellationToken);
        if (payment is null) return PaymentResult.Failure("Payment tidak ditemukan.");
        if (payment.Status == PaymentStatuses.Posted) return PaymentResult.Success(payment.Id, payment.Number);
        if (await db.OpenItemSettlementEvents.AnyAsync(x => x.SourceType == "Payment" && x.SourceId == payment.Id, cancellationToken) &&
            !await HasRecoveredSettlementAsync(payment, cancellationToken))
            return PaymentResult.Failure("This payment has an existing settlement. Ask an administrator to reconcile the legacy posting before continuing.");
        var instrumentError = await ValidateInstrumentsAsync(payment, requireCleared: true, cancellationToken);
        if (instrumentError is not null) return PaymentResult.Failure(instrumentError);
        return await ChangeStatusAsync(paymentId, baseVersion, PaymentStatuses.Approved, PaymentStatuses.Posted, principal, "POST", cancellationToken);
    }

    public async Task<PaymentMethodResult> CreateMethodAsync(
        CreatePaymentMethodCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.PaymentMethod,
                PermissionActions.Create))
        {
            return PaymentMethodResult.Failure(
                "Tidak memiliki akses membuat Payment Method.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PaymentMethodResult.Failure("Identitas actor tidak valid.");
        }

        NormalizedMethod normalized;
        try
        {
            normalized = NormalizeMethod(command);
        }
        catch (InvalidOperationException exception)
        {
            return PaymentMethodResult.Failure(exception.Message);
        }

        if (!string.IsNullOrWhiteSpace(normalized.ReferenceCode) &&
            await db.PaymentMethods.AnyAsync(
                x => x.ReferenceCode == normalized.ReferenceCode &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return PaymentMethodResult.Failure(
                "Reference Code Payment Method sudah digunakan.");
        }

        var now = DateTime.UtcNow;
        var method = new PaymentMethod
        {
            Code = await codeService.NextCodeAsync(
                PaymentMethodSequence,
                "PM",
                4),
            ReferenceCode = normalized.ReferenceCode,
            Name = normalized.Name,
            MethodType = normalized.MethodType,
            SupportsInbound = normalized.SupportsInbound,
            SupportsOutbound = normalized.SupportsOutbound,
            RequiresBankAccount = normalized.RequiresBankAccount,
            RequiresInstrument = normalized.RequiresInstrument,
            SupportsGateway = normalized.SupportsGateway,
            ClearingDays = normalized.ClearingDays,
            InternalNote = normalized.InternalNote,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.PaymentMethods.Add(method);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PaymentMethodResult.Failure(
                "Kode atau Reference Code Payment Method sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.PaymentMethod,
            method.Id.ToString(),
            $"membuat Payment Method {method.Code}.",
            after: Snapshot(method),
            cancellationToken: cancellationToken);
        return PaymentMethodResult.Success(method.Id, method.Code);
    }

    public async Task<PaymentResult> CreateAsync(
        CreatePaymentCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Create))
        {
            return PaymentResult.Failure(
                "Tidak memiliki akses membuat Payment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PaymentResult.Failure("Identitas actor tidak valid.");
        }

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.Payment, cancellationToken);
        if (entryBranch == Guid.Empty)
            return PaymentResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        NormalizedPayment normalized;
        try
        {
            normalized = await NormalizePaymentAsync(
                command,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return PaymentResult.Failure(exception.Message);
        }

        var purchaseAllocations = command.PurchaseOrderAllocations ??
            new Dictionary<Guid, decimal>();
        var salesAllocations = command.SalesOrderAllocations ??
            new Dictionary<Guid, decimal>();
        if (purchaseAllocations.Count > 0 && salesAllocations.Count > 0)
        {
            return PaymentResult.Failure(
                "Satu Payment tidak boleh sekaligus menjadi Purchase Payment dan Sales Payment.");
        }
        if (purchaseAllocations.Values.Any(x => x <= 0m) ||
            salesAllocations.Values.Any(x => x <= 0m) ||
            purchaseAllocations.Sum(x => x.Value) +
                salesAllocations.Sum(x => x.Value) > normalized.Amount)
        {
            return PaymentResult.Failure(
                "Allocation dokumen Payment wajib positif dan tidak melebihi amount.");
        }
        if (purchaseAllocations.Count > 0)
        {
            if (normalized.Direction != PaymentDirections.Outbound)
            {
                return PaymentResult.Failure(
                    "Purchase Payment wajib memakai direction Outbound.");
            }
            var ids = purchaseAllocations.Keys.ToArray();
            var orders = await db.PurchaseOrders.AsNoTracking()
                .Where(x => ids.Contains(x.Id))
                .ToListAsync(cancellationToken);
            if (orders.Count != ids.Length ||
                orders.Any(x =>
                    x.SupplierId != normalized.BusinessPartnerId ||
                    x.BranchId != normalized.BranchId ||
                    x.CurrencyId != normalized.CurrencyId ||
                    x.Status == PurchaseOrderStatuses.Cancelled))
            {
                return PaymentResult.Failure(
                    "Purchase Order Payment harus memiliki supplier, branch, dan currency yang sama.");
            }
        }
        if (salesAllocations.Count > 0)
        {
            if (normalized.Direction != PaymentDirections.Inbound)
            {
                return PaymentResult.Failure(
                    "Sales Payment wajib memakai direction Inbound.");
            }
            var ids = salesAllocations.Keys.ToArray();
            var orders = await db.SalesOrders.AsNoTracking()
                .Where(x => ids.Contains(x.Id) && !x.IsDeleted)
                .ToListAsync(cancellationToken);
            if (orders.Count != ids.Length ||
                orders.Any(x =>
                    x.CustomerId != normalized.BusinessPartnerId ||
                    x.CurrencyId != normalized.CurrencyId ||
                    x.Status == SalesOrderStatuses.Cancelled))
            {
                return PaymentResult.Failure(
                    "Sales Order Payment harus memiliki customer dan currency yang sama.");
            }
        }

        if (!string.IsNullOrWhiteSpace(normalized.IdempotencyKey))
        {
            var existing = await db.Payments.AsNoTracking()
                .Where(x => x.IdempotencyKey == normalized.IdempotencyKey)
                .Select(x => new { x.Id, x.Number })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return PaymentResult.Success(existing.Id, existing.Number);
            }
        }

        var now = DateTime.UtcNow;
        var payment = new Payment
        {
            Number = await numberService.NextAsync(
                PaymentDocumentType,
                "PAY",
                5),
            Direction = normalized.Direction,
            BalanceSide = command.Direction is PaymentDirections.Advance or PaymentDirections.Refund ? command.BalanceSide : null,
            BranchId = normalized.BranchId,
            BusinessPartnerId = normalized.BusinessPartnerId,
            CurrencyId = normalized.CurrencyId,
            PaymentMethodId = normalized.PaymentMethodId,
            CashBankAccountId = normalized.CashBankAccountId,
            PartnerBankAccountId = normalized.PartnerBankAccountId,
            TransactionDate = normalized.TransactionDate,
            ValueDate = normalized.ValueDate,
            Amount = normalized.Amount,
            ExchangeRateSnapshot = normalized.ExchangeRateSnapshot,
            ReferenceNumber = normalized.ReferenceNumber,
            IdempotencyKey = normalized.IdempotencyKey,
            Note = normalized.Note,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };

        db.Payments.Add(payment);
        foreach (var allocation in purchaseAllocations)
        {
            db.PurchaseOrderPayments.Add(new PurchaseOrderPayment
            {
                PurchaseOrderId = allocation.Key,
                PaymentId = payment.Id,
                AllocatedAmount = allocation.Value,
                LinkedAt = now,
                LinkedBy = actorId.Value
            });
        }
        foreach (var allocation in salesAllocations)
        {
            db.SalesOrderPayments.Add(new SalesOrderPayment
            {
                SalesOrderId = allocation.Key,
                PaymentId = payment.Id,
                AllocatedAmount = allocation.Value,
                LinkedAt = now,
                LinkedBy = actorId.Value
            });
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (!DatabaseFailure.IsRetryable(exception))
        {
            return PaymentResult.Failure(
                "Nomor Payment atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Payment,
            payment.Id.ToString(),
            $"membuat Payment {payment.Number}.",
            after: Snapshot(payment),
            cancellationToken: cancellationToken);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    public async Task<PaymentResult> AddAllocationAsync(
        AddPaymentAllocationCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Edit))
        {
            return PaymentResult.Failure(
                "Tidak memiliki akses mengubah Payment.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PaymentResult.Failure("Identitas actor tidak valid.");
        }

        var payment = await db.Payments
            .SingleOrDefaultAsync(
                x => x.Id == command.PaymentId,
                cancellationToken);
        if (payment is null)
        {
            return PaymentResult.Failure("Payment tidak ditemukan.");
        }
        if (payment.Status != PaymentStatuses.Draft)
        {
            return PaymentResult.Failure(
                "Allocation hanya dapat ditambahkan saat Payment masih Draft.");
        }

        if (command.BaseVersion > 0 && payment.Version != command.BaseVersion) return PaymentResult.Failure("Payment sudah berubah. Muat ulang.");
        var existingFees = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).SumAsync(x => x.FeeAmount, cancellationToken);
        var feeError = ValidateFee(payment, command.FeeAmount, existingFees + command.FeeAmount);
        if (feeError is not null) return PaymentResult.Failure(feeError);
        var openItem = await db.OpenItems
            .SingleOrDefaultAsync(
                x => x.Id == command.OpenItemId,
                cancellationToken);
        if (openItem is null)
        {
            return PaymentResult.Failure("Open Item tidak ditemukan.");
        }

        NormalizedAllocation normalized;
        try
        {
            normalized = NormalizeAllocation(
                payment,
                openItem,
                command);
        }
        catch (InvalidOperationException exception)
        {
            return PaymentResult.Failure(exception.Message);
        }

        if (await db.PaymentAllocations.AnyAsync(
                x => x.PaymentId == payment.Id &&
                     x.OpenItemId == openItem.Id,
                cancellationToken))
        {
            return PaymentResult.Failure(
                "Open Item sudah dialokasikan pada Payment ini.");
        }

        var existingAllocatedToOpenItem = await db.PaymentAllocations.IgnoreQueryFilters()
            .Where(x =>
                !x.IsDeleted && x.OpenItemId == openItem.Id &&
                x.PaymentId != payment.Id)
            .Join(
                db.Payments.IgnoreQueryFilters(),
                allocation => allocation.PaymentId,
                otherPayment => otherPayment.Id,
                (allocation, otherPayment) => new { allocation, otherPayment })
            .Where(x =>
                x.otherPayment.Status == PaymentStatuses.Draft ||
                x.otherPayment.Status == PaymentStatuses.PendingApproval ||
                x.otherPayment.Status == PaymentStatuses.Approved && (db.OpenItemSettlementEvents.Where(e => e.SourceType == "Payment" && e.SourceId == x.otherPayment.Id).Sum(e => (decimal?)e.Amount) ?? 0m) == 0m)
            .SumAsync(
                x => (decimal?)(
                    x.allocation.Amount +
                    x.allocation.DiscountAmount +
                    x.allocation.WriteOffAmount),
                cancellationToken) ?? 0m;
        var remainingOpenItem =
            openItem.OriginalAmount -
            openItem.SettledAmount -
            existingAllocatedToOpenItem;
        if (normalized.TotalSettlementAmount > remainingOpenItem)
        {
            return PaymentResult.Failure(
                $"Allocation melebihi outstanding Open Item. Sisa {remainingOpenItem:N2}.");
        }

        var currentPaymentApplied = await db.PaymentAllocations
            .Where(x => x.PaymentId == payment.Id)
            .SumAsync(
                x => (decimal?)x.Amount,
                cancellationToken) ?? 0m;
        if (currentPaymentApplied + normalized.Amount >
            payment.Amount)
        {
            return PaymentResult.Failure(
                $"Applied amount melebihi amount Payment. Sisa payment {payment.Amount - currentPaymentApplied:N2}.");
        }

        var lineNo = await db.PaymentAllocations.IgnoreQueryFilters()
            .Where(x => x.PaymentId == payment.Id)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var allocation = new PaymentAllocation
        {
            PaymentId = payment.Id,
            LineNumber = lineNo + 1,
            OpenItemId = openItem.Id,
            Amount = normalized.Amount,
            FeeAmount = command.FeeAmount, SequenceReference = Clean(command.SequenceReference, 80), MethodReference = Clean(command.MethodReference, 80), ReferenceNumber = Clean(command.ReferenceNumber, 100),
            DiscountAmount = normalized.DiscountAmount,
            WriteOffAmount = normalized.WriteOffAmount,
            RealizedFxGainLoss = normalized.RealizedFxGainLoss,
            ExchangeRateSnapshot = normalized.ExchangeRateSnapshot,
            Note = normalized.Note,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value
        };
        payment.FeeAmount = existingFees + command.FeeAmount;
        payment.AppliedAmount =
            currentPaymentApplied +
            normalized.Amount;
        payment.UpdatedAt = DateTime.UtcNow;
        payment.UpdatedBy = actorId.Value;
        payment.Version++;
        db.PaymentAllocations.Add(allocation);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Payment,
            allocation.Id.ToString(),
            $"menambah allocation Payment {payment.Number}.",
            after: new
            {
                Payment = Snapshot(payment),
                Allocation = Snapshot(allocation)
            },
            cancellationToken: cancellationToken);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    public async Task<PaymentResult> SubmitAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Submit))
        {
            return PaymentResult.Failure(
                "Tidak memiliki akses submit Payment.");
        }
        return await ChangeStatusAsync(
            paymentId,
            baseVersion,
            PaymentStatuses.Draft,
            PaymentStatuses.PendingApproval,
            principal,
            "SUBMIT",
            cancellationToken);
    }

    public async Task<PaymentResult> ApproveAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Approve))
        {
            return PaymentResult.Failure(
                "Tidak memiliki akses approve Payment.");
        }
        return await ChangeStatusAsync(
            paymentId,
            baseVersion,
            PaymentStatuses.PendingApproval,
            PaymentStatuses.Approved,
            principal,
            "APPROVE",
            cancellationToken);
    }

    public async Task<PaymentResult> CancelAsync(
        Guid paymentId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.Payment,
                PermissionActions.Cancel))
        {
            return PaymentResult.Failure(
                "Tidak memiliki akses cancel Payment.");
        }

        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PaymentResult.Failure("Identitas actor tidak valid.");
        }
        var payment = await db.Payments.SingleOrDefaultAsync(
            x => x.Id == paymentId,
            cancellationToken);
        if (payment is null)
        {
            return PaymentResult.Failure("Payment tidak ditemukan.");
        }
        if (payment.Version != baseVersion)
        {
            return PaymentResult.Failure(
                $"Payment sudah berubah. Version saat ini {payment.Version}.");
        }
        if (payment.Status is PaymentStatuses.Posted or PaymentStatuses.Reversed)
        {
            return PaymentResult.Failure(
                "Payment Posted/Reversed harus dikoreksi melalui reversal.");
        }
        if (payment.Status == PaymentStatuses.Cancelled)
        {
            return PaymentResult.Success(payment.Id, payment.Number);
        }

        var settlementPlan = payment.Status == PaymentStatuses.Approved && await db.OpenItemSettlementEvents.AnyAsync(x => x.SourceType == "Payment" && x.SourceId == payment.Id && x.Amount > 0, cancellationToken)
            ? await BuildOpenItemSettlementPlanAsync(
                payment,
                includeCurrentPayment: false,
                cancellationToken)
            : null;
        if (settlementPlan?.Errors.Count > 0)
        {
            return PaymentResult.Failure(settlementPlan.Errors);
        }

        object before = settlementPlan is null
            ? Snapshot(payment)
            : new
            {
                Payment = Snapshot(payment),
                OpenItems = settlementPlan.OpenItems
                    .Select(Snapshot)
                    .ToArray()
            };
        var advanceError = await CancelGeneratedAdvanceAsync(payment, cancellationToken, actorId.Value);
        if (advanceError is not null) return PaymentResult.Failure(advanceError);
        var now = DateTime.UtcNow;
        payment.Status = PaymentStatuses.Cancelled;
        await CancelUnpostedWithholdingsAsync(payment, actorId.Value, now, cancellationToken);
        payment.CancelledAt = now;
        payment.CancelledBy = actorId.Value;
        payment.UpdatedAt = now;
        payment.UpdatedBy = actorId.Value;
        payment.Version++;
        if (settlementPlan is not null)
        {
            ApplyOpenItemSettlementPlan(
                settlementPlan,
                actorId.Value,
                now, payment);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CANCEL",
            PermissionResources.Payment,
            payment.Id.ToString(),
            $"membatalkan Payment {payment.Number}.",
            before,
            settlementPlan is null
                ? Snapshot(payment)
                : new
                {
                    Payment = Snapshot(payment),
                    OpenItems = settlementPlan.OpenItems
                        .Select(Snapshot)
                        .ToArray()
                },
            cancellationToken: cancellationToken);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    private async Task<PaymentResult> ChangeStatusAsync(
        Guid paymentId,
        long baseVersion,
        string expectedStatus,
        string targetStatus,
        ClaimsPrincipal principal,
        string action,
        CancellationToken cancellationToken)
    {
        if (targetStatus == PaymentStatuses.Approved && workflows is not null &&
            await workflows.RequiresInboxAsync(PermissionResources.Payment, paymentId, cancellationToken))
            return PaymentResult.Failure("Use the Approval Inbox for this document.");
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return PaymentResult.Failure("Identitas actor tidak valid.");
        }
        var payment = await db.Payments.SingleOrDefaultAsync(
            x => x.Id == paymentId,
            cancellationToken);
        if (payment is null)
        {
            return PaymentResult.Failure("Payment tidak ditemukan.");
        }
        if (payment.Version != baseVersion)
        {
            return PaymentResult.Failure(
                $"Payment sudah berubah. Version saat ini {payment.Version}.");
        }
        if (payment.Status != expectedStatus)
        {
            return PaymentResult.Failure(
                $"Payment harus berstatus {expectedStatus}.");
        }

        if (targetStatus is PaymentStatuses.PendingApproval or PaymentStatuses.Approved or PaymentStatuses.Posted)
        {
            var cashAccountError = await CashBankAccountPolicy.ValidateAsync(db, payment.CashBankAccountId, payment.CurrencyId, cancellationToken);
            if (cashAccountError is not null) return PaymentResult.Failure(cashAccountError);
            var withholdingError = await ValidateWithholdingForStatusAsync(payment, principal, cancellationToken);
            if (withholdingError is not null) return PaymentResult.Failure(withholdingError);
        }

        if (targetStatus == PaymentStatuses.PendingApproval)
        {
            if (payment.Direction is PaymentDirections.Advance or PaymentDirections.Refund && payment.BalanceSide is not "Customer" and not "Supplier") return PaymentResult.Failure("Pilih pihak Customer/Supplier untuk titipan atau refund.");
            var cashAllocations = await db.PaymentAllocations.Where(x => x.PaymentId == payment.Id).SumAsync(x => x.Amount, cancellationToken);
            if (payment.Direction == PaymentDirections.Refund && cashAllocations != payment.Amount) return PaymentResult.Failure("Refund harus seluruhnya dialokasikan ke kredit/retur/titipan yang sesuai.");
            if (payment.Direction == PaymentDirections.Advance && cashAllocations != 0) return PaymentResult.Failure("Titipan baru tidak boleh melunasi tagihan; gunakan Pemakaian Titipan setelah efektif.");
            var instrumentError = await ValidateInstrumentsAsync(payment, requireCleared: false, cancellationToken);
            if (instrumentError is not null) return PaymentResult.Failure(instrumentError);
            var allocationCount = await db.PaymentAllocations.CountAsync(
                x => x.PaymentId == payment.Id,
                cancellationToken);
            if (payment.Direction != PaymentDirections.Advance &&
                allocationCount == 0)
            {
                return PaymentResult.Failure(
                    "Payment non-advance wajib memiliki minimal satu allocation.");
            }
            if (payment.AppliedAmount <= 0m &&
                payment.Direction != PaymentDirections.Advance)
            {
                return PaymentResult.Failure(
                    "Applied amount wajib lebih dari 0.");
            }
            if (payment.AppliedAmount > payment.Amount)
            {
                return PaymentResult.Failure(
                    "Applied amount tidak boleh melebihi amount payment.");
            }
        }

        var settlementPlan = targetStatus == PaymentStatuses.Posted
            ? await BuildOpenItemSettlementPlanAsync(
                payment,
                includeCurrentPayment: true,
                cancellationToken)
            : null;
        if (settlementPlan?.Errors.Count > 0)
        {
            return PaymentResult.Failure(settlementPlan.Errors);
        }

        object before = settlementPlan is null
            ? Snapshot(payment)
            : new
            {
                Payment = Snapshot(payment),
                OpenItems = settlementPlan.OpenItems
                    .Select(Snapshot)
                    .ToArray()
            };
        // Reserve the advance number before the payment becomes immutable. Numbering
        // may save its counter; posting and all balances are staged together below.
        if (settlementPlan is not null) await CreateGeneratedAdvanceAsync(payment, actorId.Value, cancellationToken);
        var now = DateTime.UtcNow;
        payment.Status = targetStatus;
        payment.UpdatedAt = now;
        payment.UpdatedBy = actorId.Value;
        if (targetStatus == PaymentStatuses.PendingApproval)
        {
            payment.SubmittedAt = now;
            payment.SubmittedBy = actorId.Value;
        }
        if (targetStatus == PaymentStatuses.Approved)
        {
            payment.ApprovedAt = now;
            payment.ApprovedBy = actorId.Value;
        }
        if (targetStatus == PaymentStatuses.Posted)
        {
            payment.PostedAt = now;
            payment.PostedBy = actorId.Value;
            foreach (var record in await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty).ToArrayAsync(cancellationToken))
            {
                record.Status = PaymentWithholdingStatuses.Posted;
                record.PostedAt = now; record.PostedBy = actorId.Value;
                record.UpdatedAt = now; record.UpdatedBy = actorId.Value; record.Version++;
            }
        }
        payment.Version++;
        if (targetStatus == PaymentStatuses.PendingApproval && workflows is not null)
        {
            var workflowError = await workflows.StartAsync(PermissionResources.Payment, payment.Id, "payment", payment.Version,
                payment.Number, payment.Amount, payment.CreatedBy, principal, cancellationToken);
            if (workflowError is not null) return PaymentResult.Failure(workflowError);
        }
        if (settlementPlan is not null)
        {
            ApplyOpenItemSettlementPlan(
                settlementPlan,
                actorId.Value,
                now, payment);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            action,
            PermissionResources.Payment,
            payment.Id.ToString(),
            $"{action.ToLowerInvariant()} Payment {payment.Number}.",
            before,
            settlementPlan is null
                ? Snapshot(payment)
                : new
                {
                    Payment = Snapshot(payment),
                    OpenItems = settlementPlan.OpenItems
                        .Select(Snapshot)
                        .ToArray()
                },
            cancellationToken: cancellationToken);
        return PaymentResult.Success(payment.Id, payment.Number);
    }

    private async Task<OpenItemSettlementPlan> BuildOpenItemSettlementPlanAsync(
        Payment payment,
        bool includeCurrentPayment,
        CancellationToken cancellationToken)
    {
        var allocations = await db.PaymentAllocations
            .Where(x => x.PaymentId == payment.Id)
            .ToListAsync(cancellationToken);
        if (allocations.Count == 0)
        {
            return new OpenItemSettlementPlan(
                Array.Empty<OpenItem>(),
                new Dictionary<Guid, decimal>(),
                Array.Empty<string>());
        }

        var currentSettlements = allocations
            .GroupBy(x => x.OpenItemId)
            .ToDictionary(
                x => x.Key,
                x => x.Sum(allocation =>
                    allocation.Amount +
                    allocation.DiscountAmount +
                    allocation.WriteOffAmount));
        var openItemIds = currentSettlements.Keys.ToArray();
        var withholdings = await db.PaymentWithholdings.Where(x => x.PaymentId == payment.Id && x.ArchiveKey == Guid.Empty &&
            (x.Status == PaymentWithholdingStatuses.Draft || x.Status == PaymentWithholdingStatuses.Posted)).ToArrayAsync(cancellationToken);
        var withholdingIds = withholdings.Select(x => x.Id).ToArray();
        var recordedWithholdings = await db.OpenItemSettlementEvents.Where(x => x.SourceType == "PaymentWithholding" && withholdingIds.Contains(x.SourceId))
            .GroupBy(x => x.SourceId).Select(x => new { Id = x.Key, Amount = x.Sum(y => y.Amount) })
            .ToDictionaryAsync(x => x.Id, x => x.Amount, cancellationToken);
        var withholdingDeltas = withholdings.ToDictionary(x => x.Id, x =>
            (includeCurrentPayment ? x.Amount : 0) - recordedWithholdings.GetValueOrDefault(x.Id));
        var openItems = await db.OpenItems
            .Where(x => openItemIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken);
        var recordedSettlements = await db.OpenItemSettlementEvents
            .Where(x => openItemIds.Contains(x.OpenItemId) && (x.SourceType == "Payment" && x.SourceId == payment.Id ||
                x.SourceType == "PaymentWithholding" && withholdingIds.Contains(x.SourceId)))
            .GroupBy(x => x.OpenItemId)
            .Select(x => new { OpenItemId = x.Key, Amount = x.Sum(y => y.Amount) })
            .ToDictionaryAsync(x => x.OpenItemId, x => x.Amount, cancellationToken);
        var reservedSettlements = await db.PaymentAllocations.IgnoreQueryFilters()
            .Where(x =>
                !x.IsDeleted && openItemIds.Contains(x.OpenItemId) &&
                x.PaymentId != payment.Id)
            .Join(
                db.Payments.IgnoreQueryFilters(),
                allocation => allocation.PaymentId,
                otherPayment => otherPayment.Id,
                (allocation, otherPayment) => new { allocation, otherPayment })
            .Where(x =>
                x.otherPayment.Status == PaymentStatuses.Draft ||
                x.otherPayment.Status == PaymentStatuses.PendingApproval ||
                x.otherPayment.Status == PaymentStatuses.Approved && (db.OpenItemSettlementEvents.Where(e => e.SourceType == "Payment" && e.SourceId == x.otherPayment.Id).Sum(e => (decimal?)e.Amount) ?? 0m) == 0m)
            .GroupBy(x => x.allocation.OpenItemId)
            .Select(x => new
            {
                OpenItemId = x.Key,
                Amount = x.Sum(y =>
                    y.allocation.Amount +
                    y.allocation.DiscountAmount +
                    y.allocation.WriteOffAmount)
            })
            .ToDictionaryAsync(x => x.OpenItemId, x => x.Amount, cancellationToken);

        var errors = new List<string>();
        var targetSettledAmounts = new Dictionary<Guid, decimal>();
        foreach (var currentSettlement in currentSettlements)
        {
            var openItemId = currentSettlement.Key;
            var currentAmount = currentSettlement.Value;
            if (!openItems.TryGetValue(openItemId, out var openItem))
            {
                errors.Add("Open Item allocation tidak ditemukan.");
                continue;
            }

            var reservedAmount = reservedSettlements.GetValueOrDefault(openItemId);
            // An explicitly audited legacy import describes an AR reduction that
            // already happened. Its later cash posting must not settle AR twice.
            var recordedAmount = recordedSettlements.GetValueOrDefault(openItemId);
            var targetAmount = openItem.SettledAmount + (includeCurrentPayment ? currentAmount - recordedAmount : -recordedAmount);
            if (targetAmount < 0) errors.Add("Existing payment settlement requires reconciliation before cancellation.");
            if (includeCurrentPayment &&
                openItem.Status is OpenItemStatuses.Cancelled or
                    OpenItemStatuses.OnHold)
            {
                errors.Add(
                    $"Open Item {openItem.Number} tidak tersedia untuk settlement.");
            }
            if (includeCurrentPayment &&
                targetAmount + reservedAmount > openItem.OriginalAmount)
            {
                errors.Add(
                    $"Settlement Payment melebihi outstanding Open Item {openItem.Number}.");
            }
            if (targetAmount > openItem.OriginalAmount)
            {
                errors.Add(
                    $"Open Item {openItem.Number} memiliki settlement aktif melebihi original amount.");
            }
            targetSettledAmounts[openItemId] = targetAmount;
        }

        return new OpenItemSettlementPlan(
            openItems.Values.ToArray(),
            targetSettledAmounts,
            errors, withholdings, withholdingDeltas);
    }

    private void ApplyOpenItemSettlementPlan(
        OpenItemSettlementPlan plan,
        Guid actorId,
        DateTime now, Payment payment, DateOnly? effectiveDate = null)
    {
        foreach (var openItem in plan.OpenItems)
        {
            var targetSettledAmount =
                plan.TargetSettledAmounts.GetValueOrDefault(openItem.Id);
            var targetStatus = EffectiveOpenItemStatus(
                openItem,
                targetSettledAmount);
            var taxChanges = (plan.Withholdings ?? []).Where(x => x.OpenItemId == openItem.Id)
                .Select(x => (Record: x, Delta: plan.WithholdingDeltas!.GetValueOrDefault(x.Id))).Where(x => x.Delta != 0).ToArray();
            if (openItem.SettledAmount == targetSettledAmount &&
                openItem.Status == targetStatus && taxChanges.Length == 0)
            {
                continue;
            }

            var delta = targetSettledAmount - openItem.SettledAmount;
            var taxDelta = taxChanges.Sum(x => x.Delta);
            if (delta - taxDelta != 0) db.OpenItemSettlementEvents.Add(new SOPMODEL.Entities.Distribution.OpenItemSettlementEvent
            {
                OpenItemId = openItem.Id, SourceType = "Payment", SourceId = payment.Id, SourceNumber = payment.Number,
                EffectiveDate = effectiveDate ?? (delta > 0 ? payment.TransactionDate : DateOnly.FromDateTime(now)), Amount = delta - taxDelta, CreatedBy = actorId
            });
            foreach (var change in taxChanges) db.OpenItemSettlementEvents.Add(new SOPMODEL.Entities.Distribution.OpenItemSettlementEvent
            {
                OpenItemId = openItem.Id, SourceType = "PaymentWithholding", SourceId = change.Record.Id, SourceNumber = change.Record.Number,
                EffectiveDate = effectiveDate ?? change.Record.TaxDate, Amount = change.Delta, CreatedBy = actorId
            });
            openItem.NonCashSettledAmount += taxDelta;
            openItem.SettledAmount = targetSettledAmount;
            openItem.Status = targetStatus;
            openItem.UpdatedAt = now;
            openItem.UpdatedBy = actorId;
            openItem.Version++;
        }
    }

    private static string EffectiveOpenItemStatus(
        OpenItem openItem,
        decimal settledAmount)
    {
        if (openItem.Status is OpenItemStatuses.OnHold or OpenItemStatuses.Cancelled) return openItem.Status;
        if (settledAmount == 0m)
        {
            return OpenItemStatuses.Open;
        }
        return settledAmount >= openItem.OriginalAmount
            ? OpenItemStatuses.Settled
            : OpenItemStatuses.PartiallySettled;
    }

    private async Task<NormalizedPayment> NormalizePaymentAsync(
        CreatePaymentCommand command,
        CancellationToken cancellationToken)
    {
        var direction = RequiredAllowed(
            command.Direction,
            PaymentDirections.All,
            "Direction");
        if (direction is PaymentDirections.Advance or PaymentDirections.Refund)
        {
            if (command.BalanceSide is not "Customer" and not "Supplier" || !command.BusinessPartnerId.HasValue)
                throw new InvalidOperationException("Titipan/refund memerlukan pihak Customer/Supplier dan business partner.");
            if (!await db.BusinessPartners.AnyAsync(x => x.Id == command.BusinessPartnerId && (x.PartnerType == command.BalanceSide || x.PartnerType == "Both"), cancellationToken))
                throw new InvalidOperationException("Tipe business partner tidak sesuai pihak titipan/refund.");
        }
        var amount = Positive(command.Amount, "Amount");
        var rate = Positive(
            command.ExchangeRateSnapshot == 0m
                ? 1m
                : command.ExchangeRateSnapshot,
            "Exchange Rate Snapshot");
        if (command.ValueDate < command.TransactionDate)
        {
            throw new InvalidOperationException(
                "Value date tidak boleh lebih awal dari transaction date.");
        }

        var branch = await db.Branches.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.BranchId &&
                     x.IsActive,
                cancellationToken);
        if (branch is null)
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }

        if (command.BusinessPartnerId.HasValue &&
            !await db.BusinessPartners.AsNoTracking()
                .AnyAsync(
                    x => x.Id == command.BusinessPartnerId &&
                         x.IsActive,
                    cancellationToken))
        {
            throw new InvalidOperationException(
                "Business Partner tidak valid.");
        }

        if (!await db.Currencies.AsNoTracking()
                .AnyAsync(
                    x => x.Id == command.CurrencyId &&
                         x.IsActive,
                    cancellationToken))
        {
            throw new InvalidOperationException("Currency tidak valid.");
        }

        var method = await db.PaymentMethods.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.PaymentMethodId &&
                     x.IsActive &&
                     !x.IsDeleted,
                cancellationToken);
        if (method is null)
        {
            throw new InvalidOperationException(
                "Payment Method tidak valid.");
        }
        var inbound = direction == PaymentDirections.Inbound || direction == PaymentDirections.Advance && command.BalanceSide == "Customer" || direction == PaymentDirections.Refund && command.BalanceSide == "Supplier";
        if (inbound &&
            !method.SupportsInbound)
        {
            throw new InvalidOperationException(
                "Payment Method tidak mendukung inbound payment.");
        }
        if (!inbound && direction != PaymentDirections.Transfer &&
            !method.SupportsOutbound)
        {
            throw new InvalidOperationException(
                "Payment Method tidak mendukung outbound payment.");
        }

        if (method.RequiresBankAccount &&
            !command.CashBankAccountId.HasValue)
        {
            throw new InvalidOperationException(
                "Cash/Bank Account wajib untuk Payment Method ini.");
        }
        var accountError = await CashBankAccountPolicy.ValidateAsync(db, command.CashBankAccountId, command.CurrencyId, cancellationToken);
        if (accountError is not null) throw new InvalidOperationException(accountError);

        if (command.PartnerBankAccountId.HasValue)
        {
            if (!command.BusinessPartnerId.HasValue)
            {
                throw new InvalidOperationException(
                    "Partner Bank Account membutuhkan Business Partner.");
            }
            if (!await db.PartnerBankAccounts.AsNoTracking()
                    .AnyAsync(
                        x => x.Id == command.PartnerBankAccountId &&
                             x.BusinessPartnerId ==
                             command.BusinessPartnerId &&
                             x.CurrencyId == command.CurrencyId &&
                             x.IsActive &&
                             !x.IsDeleted,
                        cancellationToken))
            {
                throw new InvalidOperationException(
                    "Partner Bank Account tidak valid untuk partner/currency Payment.");
            }
        }

        return new NormalizedPayment(
            direction,
            command.BranchId,
            command.BusinessPartnerId,
            command.CurrencyId,
            command.PaymentMethodId,
            command.CashBankAccountId,
            command.PartnerBankAccountId,
            command.TransactionDate,
            command.ValueDate,
            amount,
            rate,
            Clean(command.ReferenceNumber, 70),
            Clean(command.Note, 1000),
            Clean(command.IdempotencyKey, 120));
    }

    private static NormalizedMethod NormalizeMethod(
        CreatePaymentMethodCommand command)
    {
        var name = Required(command.Name, "Name", 200);
        var methodType = RequiredAllowed(
            command.MethodType,
            PaymentMethodTypes.All,
            "Method Type");
        if (!command.SupportsInbound &&
            !command.SupportsOutbound &&
            methodType is not PaymentMethodTypes.WriteOff and
                not PaymentMethodTypes.Refund)
        {
            throw new InvalidOperationException(
                "Payment Method harus mendukung inbound, outbound, atau merupakan method khusus.");
        }
        if (command.ClearingDays < 0)
        {
            throw new InvalidOperationException(
                "Clearing days tidak boleh negatif.");
        }
        return new NormalizedMethod(
            Clean(command.ReferenceCode, 50),
            name,
            methodType,
            command.SupportsInbound,
            command.SupportsOutbound,
            command.RequiresBankAccount,
            command.RequiresInstrument,
            command.SupportsGateway,
            command.ClearingDays,
            Clean(command.InternalNote, 1000));
    }

    private static NormalizedAllocation NormalizeAllocation(
        Payment payment,
        OpenItem openItem,
        AddPaymentAllocationCommand command)
    {
        if (openItem.Status is OpenItemStatuses.Cancelled or OpenItemStatuses.OnHold or
            OpenItemStatuses.Settled)
        {
            throw new InvalidOperationException(
                "Open Item tidak tersedia untuk settlement.");
        }
        if (payment.BusinessPartnerId != openItem.BusinessPartnerId)
        {
            throw new InvalidOperationException(
                "Open Item harus milik Business Partner Payment.");
        }
        if (payment.BranchId != openItem.BranchId)
        {
            throw new InvalidOperationException(
                "Open Item harus berada pada Branch yang sama.");
        }
        if (payment.CurrencyId != openItem.CurrencyId)
        {
            throw new InvalidOperationException(
                "Currency Open Item harus sama dengan Payment.");
        }
        if (!DirectionSupportsOpenItem(
                payment,
                openItem.ItemType))
        {
            throw new InvalidOperationException(
                "Direction Payment tidak cocok dengan tipe Open Item.");
        }

        var amount = Positive(command.Amount, "Allocation Amount");
        var discount = NonNegative(
            command.DiscountAmount,
            "Discount Amount");
        var writeOff = NonNegative(
            command.WriteOffAmount,
            "Write-off Amount");
        if(command.RealizedFxGainLoss!=0)throw new InvalidOperationException("Realized FX is calculated from verified carrying value when the payment is posted.");
        if (payment.Direction == PaymentDirections.Refund && (discount != 0 || writeOff != 0)) throw new InvalidOperationException("Refund tidak memakai diskon/write-off.");
        if (payment.TransactionDate < openItem.DocumentDate) throw new InvalidOperationException("Tanggal pembayaran mendahului dokumen asal.");
        var rate = Positive(
            command.ExchangeRateSnapshot == 0m
                ? payment.ExchangeRateSnapshot
                : command.ExchangeRateSnapshot,
            "Exchange Rate Snapshot");
        var total = amount + discount + writeOff;
        if (total <= 0m)
        {
            throw new InvalidOperationException(
                "Total settlement harus lebih dari 0.");
        }
        return new NormalizedAllocation(
            amount,
            discount,
            writeOff,
            command.RealizedFxGainLoss,
            rate,
            Clean(command.Note, 500),
            total);
    }

    private static bool DirectionSupportsOpenItem(
        Payment payment,
        string openItemType) =>
        payment.Direction switch
        {
            PaymentDirections.Inbound =>
                openItemType == OpenItemTypes.Receivable,
            PaymentDirections.Outbound =>
                openItemType == OpenItemTypes.Payable,
            PaymentDirections.Refund =>
                payment.BalanceSide == "Customer" ? openItemType is OpenItemTypes.CustomerAdvance or OpenItemTypes.CreditNote :
                payment.BalanceSide == "Supplier" && openItemType is OpenItemTypes.SupplierAdvance or OpenItemTypes.DebitNote,
            PaymentDirections.Advance => false,
            _ => false
        };

    private async Task<bool> CanAsync(
        ClaimsPrincipal principal,
        string resource,
        string action) =>
        await permissionChecker.HasPermissionAsync(
            principal,
            resource,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static string Required(
        string? value,
        string label,
        int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new InvalidOperationException($"{label} wajib diisi.");
        }
        return trimmed.Length > maximumLength
            ? throw new InvalidOperationException(
                $"{label} maksimum {maximumLength} karakter.")
            : trimmed;
    }

    private static string RequiredAllowed(
        string? value,
        IReadOnlyCollection<string> allowed,
        string label)
    {
        var text = Required(value, label, 50);
        if (!allowed.Contains(text, StringComparer.Ordinal))
        {
            throw new InvalidOperationException($"{label} tidak valid.");
        }
        return text;
    }

    private static decimal Positive(decimal value, string label) =>
        value > 0m
            ? value
            : throw new InvalidOperationException(
                $"{label} wajib lebih dari 0.");

    private static decimal NonNegative(decimal value, string label) =>
        value >= 0m
            ? value
            : throw new InvalidOperationException(
                $"{label} tidak boleh negatif.");

    private static string? Clean(string? value, int maximumLength)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return null;
        }
        return trimmed.Length > maximumLength
            ? trimmed[..maximumLength]
            : trimmed;
    }

    private static object Snapshot(PaymentMethod method) => new
    {
        method.Id,
        method.Code,
        method.ReferenceCode,
        method.Name,
        method.MethodType,
        method.SupportsInbound,
        method.SupportsOutbound,
        method.RequiresBankAccount,
        method.RequiresInstrument,
        method.SupportsGateway,
        method.ClearingDays,
        method.IsActive,
        method.Version
    };

    private static object Snapshot(Payment payment) => new
    {
        payment.Id,
        payment.Number,
        payment.Direction,
        payment.BalanceSide,
        payment.BranchId,
        payment.BusinessPartnerId,
        payment.CurrencyId,
        payment.PaymentMethodId,
        payment.Amount,
        payment.AppliedAmount,
        payment.FeeAmount, payment.WithholdingAmount, payment.NetPaymentAmount, payment.CashAmount,
        payment.UnappliedAmount,
        payment.Status,
        payment.ReversalJournalEntryId, payment.ReversalDate, payment.ReversalReason, payment.ReversedAt, payment.ReversedBy,
        payment.Version
    };

    private static object Snapshot(PaymentAllocation allocation) => new
    {
        allocation.Id,
        allocation.PaymentId,
        allocation.LineNumber,
        allocation.OpenItemId,
        allocation.Amount,
        allocation.WithholdingAmount, allocation.NetCashAllocationAmount,
        allocation.FeeAmount, allocation.SequenceReference, allocation.MethodReference, allocation.ReferenceNumber,
        allocation.DiscountAmount,
        allocation.WriteOffAmount,
        allocation.RealizedFxGainLoss,
        allocation.ExchangeRateSnapshot,
        allocation.IsDeleted,
        allocation.DeletedAt,
        allocation.DeletedBy,
        allocation.ArchiveKey,
        allocation.Version
    };

    private static object Snapshot(OpenItem openItem) => new
    {
        openItem.Id,
        openItem.Number,
        openItem.ItemType,
        openItem.BranchId,
        openItem.BusinessPartnerId,
        openItem.CurrencyId,
        openItem.SourceType,
        openItem.SourceNumber,
        openItem.OriginalAmount,
        openItem.SettledAmount,
        openItem.OutstandingAmount,
        openItem.Status,
        openItem.Version
    };

    private sealed record NormalizedMethod(
        string? ReferenceCode,
        string Name,
        string MethodType,
        bool SupportsInbound,
        bool SupportsOutbound,
        bool RequiresBankAccount,
        bool RequiresInstrument,
        bool SupportsGateway,
        int ClearingDays,
        string? InternalNote);

    private sealed record NormalizedPayment(
        string Direction,
        Guid BranchId,
        Guid? BusinessPartnerId,
        Guid CurrencyId,
        Guid PaymentMethodId,
        Guid? CashBankAccountId,
        Guid? PartnerBankAccountId,
        DateOnly TransactionDate,
        DateOnly ValueDate,
        decimal Amount,
        decimal ExchangeRateSnapshot,
        string? ReferenceNumber,
        string? Note,
        string? IdempotencyKey);

    private sealed record NormalizedAllocation(
        decimal Amount,
        decimal DiscountAmount,
        decimal WriteOffAmount,
        decimal RealizedFxGainLoss,
        decimal ExchangeRateSnapshot,
        string? Note,
        decimal TotalSettlementAmount);

    private sealed record OpenItemSettlementPlan(
        IReadOnlyCollection<OpenItem> OpenItems,
        IReadOnlyDictionary<Guid, decimal> TargetSettledAmounts,
        IReadOnlyList<string> Errors,
        IReadOnlyList<PaymentWithholding>? Withholdings = null,
        IReadOnlyDictionary<Guid, decimal>? WithholdingDeltas = null);
}
