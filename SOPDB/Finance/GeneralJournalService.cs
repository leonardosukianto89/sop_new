using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Finance;

public sealed class GeneralJournalService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    TransactionNumberService numberService,
    AuditService audit,
    SOPDB.Workflow.DocumentWorkflowBridge? workflows = null) : IGeneralJournalService
{
    public const string JournalEntryDocumentType = "GENERAL_JOURNAL";

    public async Task<JournalEntryResult> CreateAsync(
        CreateJournalEntryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Create))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses membuat General Journal.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }

        using var entry = db.BeginTransactionEntry();
        var entryBranch = await db.ResolveTransactionEntryBranchAsync(command.BranchId, principal,
            PermissionResources.GeneralJournal, cancellationToken);
        if (entryBranch == Guid.Empty)
            return JournalEntryResult.Failure("Pilih Branch yang diizinkan atau atur Default Branch pada profil User.");
        command = command with { BranchId = entryBranch };

        NormalizedHeader normalized;
        try
        {
            normalized = await NormalizeHeaderAsync(command, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return JournalEntryResult.Failure(exception.Message);
        }

        if (!string.IsNullOrWhiteSpace(normalized.IdempotencyKey))
        {
            var existing = await db.JournalEntries.AsNoTracking()
                .Where(x => x.IdempotencyKey == normalized.IdempotencyKey)
                .Select(x => new { x.Id, x.Number })
                .SingleOrDefaultAsync(cancellationToken);
            if (existing is not null)
            {
                return JournalEntryResult.Success(
                    existing.Id,
                    existing.Number);
            }
        }

        var now = DateTime.UtcNow;
        var journal = new JournalEntry
        {
            Number = await numberService.NextAsync(
                JournalEntryDocumentType,
                "GL",
                5),
            BranchId = normalized.BranchId,
            FiscalPeriodId = normalized.FiscalPeriodId,
            CurrencyId = normalized.CurrencyId,
            DocumentDate = normalized.DocumentDate,
            PostingDate = normalized.PostingDate,
            ReferenceNumber = normalized.ReferenceNumber,
            Description = normalized.Description,
            IdempotencyKey = normalized.IdempotencyKey,
            SourceType = JournalEntrySources.Manual,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.JournalEntries.Add(journal);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return JournalEntryResult.Failure(
                "Nomor General Journal atau idempotency key sudah digunakan.");
        }

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.GeneralJournal,
            journal.Id.ToString(),
            $"membuat General Journal {journal.Number}.",
            after: Snapshot(journal),
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(journal.Id, journal.Number);
    }

    public async Task<JournalEntryResult> AddLineAsync(
        AddJournalEntryLineCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Edit))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses mengubah General Journal.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }

        var journal = await db.JournalEntries.SingleOrDefaultAsync(
            x => x.Id == command.JournalEntryId,
            cancellationToken);
        if (journal is null)
        {
            return JournalEntryResult.Failure("General Journal tidak ditemukan.");
        }
        if (journal.Status != JournalEntryStatuses.Draft || journal.SourceType != JournalEntrySources.Manual)
        {
            return JournalEntryResult.Failure(
                "Lines can be changed only on a Manual Draft journal. Generated source journals must be corrected through their source.");
        }

        NormalizedLine normalized;
        try
        {
            normalized = await NormalizeLineAsync(
                command,
                allowManualJournalOnly: true,
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return JournalEntryResult.Failure(exception.Message);
        }

        var lineNo = await db.JournalEntryLines
            .Where(x => x.JournalEntryId == journal.Id)
            .Select(x => (int?)x.LineNumber)
            .MaxAsync(cancellationToken) ?? 0;
        var line = new JournalEntryLine
        {
            JournalEntryId = journal.Id,
            LineNumber = lineNo + 1,
            FinanceAccountId = normalized.FinanceAccountId,
            DepartmentId = normalized.DepartmentId,
            BusinessPartnerId = normalized.BusinessPartnerId,
            ProductId = normalized.ProductId,
            CurrencyId = normalized.CurrencyId,
            DebitAmount = normalized.DebitAmount,
            CreditAmount = normalized.CreditAmount,
            ExchangeRateSnapshot = normalized.ExchangeRateSnapshot,
            BaseDebitAmount = normalized.BaseDebitAmount,
            BaseCreditAmount = normalized.BaseCreditAmount,
            Description = normalized.Description,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value
        };
        journal.TotalDebit += line.BaseDebitAmount;
        journal.TotalCredit += line.BaseCreditAmount;
        journal.UpdatedAt = DateTime.UtcNow;
        journal.UpdatedBy = actorId.Value;
        journal.Version++;
        db.JournalEntryLines.Add(line);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE_LINE",
            PermissionResources.GeneralJournal,
            line.Id.ToString(),
            $"menambah line {line.LineNumber} General Journal {journal.Number}.",
            after: new
            {
                Journal = Snapshot(journal),
                Line = Snapshot(line)
            },
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(journal.Id, journal.Number);
    }

    public async Task<JournalEntryResult> UpdateHeaderAsync(
        UpdateJournalEntryHeaderCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Edit))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses mengubah General Journal.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }

        var journal = await db.JournalEntries.SingleOrDefaultAsync(
            x => x.Id == command.JournalEntryId,
            cancellationToken);
        if (journal is null)
        {
            return JournalEntryResult.Failure("General Journal tidak ditemukan.");
        }
        if (journal.Version != command.BaseVersion)
        {
            return JournalEntryResult.Failure(
                $"General Journal sudah berubah. Version saat ini {journal.Version}.");
        }
        if (journal.Status != JournalEntryStatuses.Draft || journal.SourceType != JournalEntrySources.Manual)
        {
            return JournalEntryResult.Failure(
                "Headers can be changed only on a Manual Draft journal. Generated source journals must be corrected through their source.");
        }

        NormalizedHeader normalized;
        try
        {
            normalized = await NormalizeHeaderAsync(
                new CreateJournalEntryCommand(
                    command.BranchId,
                    command.DocumentDate,
                    command.PostingDate,
                    command.CurrencyId,
                    command.ReferenceNumber,
                    command.Description,
                    journal.IdempotencyKey),
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return JournalEntryResult.Failure(exception.Message);
        }

        var before = Snapshot(journal);
        journal.BranchId = normalized.BranchId;
        journal.FiscalPeriodId = normalized.FiscalPeriodId;
        journal.CurrencyId = normalized.CurrencyId;
        journal.DocumentDate = normalized.DocumentDate;
        journal.PostingDate = normalized.PostingDate;
        journal.ReferenceNumber = normalized.ReferenceNumber;
        journal.Description = normalized.Description;
        journal.UpdatedAt = DateTime.UtcNow;
        journal.UpdatedBy = actorId.Value;
        journal.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "UPDATE",
            PermissionResources.GeneralJournal,
            journal.Id.ToString(),
            $"mengubah header General Journal {journal.Number}.",
            before,
            Snapshot(journal),
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(journal.Id, journal.Number);
    }

    public async Task<JournalEntryResult> SubmitAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Submit))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses submit General Journal.");
        }
        return await ChangeStatusAsync(
            journalEntryId,
            baseVersion,
            JournalEntryStatuses.Draft,
            JournalEntryStatuses.PendingApproval,
            principal,
            "SUBMIT",
            cancellationToken);
    }

    public async Task<JournalEntryResult> ApproveAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (workflows is not null && await workflows.RequiresInboxAsync(PermissionResources.GeneralJournal, journalEntryId, cancellationToken))
            return JournalEntryResult.Failure("Use the Approval Inbox for this document.");
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Approve))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses approve General Journal.");
        }
        return await ChangeStatusAsync(
            journalEntryId,
            baseVersion,
            JournalEntryStatuses.PendingApproval,
            JournalEntryStatuses.Approved,
            principal,
            "APPROVE",
            cancellationToken);
    }

    public async Task<JournalEntryResult> PostAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Post))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses posting General Journal.");
        }
        return await ChangeStatusAsync(
            journalEntryId,
            baseVersion,
            JournalEntryStatuses.Approved,
            JournalEntryStatuses.Posted,
            principal,
            "POST",
            cancellationToken);
    }

    public async Task<JournalEntryResult> CancelAsync(
        Guid journalEntryId,
        long baseVersion,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Cancel))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses cancel General Journal.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }

        var journal = await db.JournalEntries.SingleOrDefaultAsync(
            x => x.Id == journalEntryId,
            cancellationToken);
        if (journal is null)
        {
            return JournalEntryResult.Failure("General Journal tidak ditemukan.");
        }
        if (journal.Version != baseVersion)
        {
            return JournalEntryResult.Failure(
                $"General Journal sudah berubah. Version saat ini {journal.Version}.");
        }
        if (journal.Status is JournalEntryStatuses.Posted or
            JournalEntryStatuses.Reversed)
        {
            return JournalEntryResult.Failure(
                "General Journal Posted/Reversed harus dikoreksi melalui reversal.");
        }
        if (journal.Status == JournalEntryStatuses.Cancelled)
        {
            // Also reconciles approvals left running by an older application version.
            if (workflows is not null)
                await workflows.CancelForDocumentAsync(PermissionResources.GeneralJournal, journal.Id, principal, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return JournalEntryResult.Success(journal.Id, journal.Number);
        }

        var before = Snapshot(journal);
        if (workflows is not null)
            await workflows.CancelForDocumentAsync(PermissionResources.GeneralJournal, journal.Id, principal, cancellationToken);
        journal.Status = JournalEntryStatuses.Cancelled;
        journal.CancelledAt = DateTime.UtcNow;
        journal.CancelledBy = actorId.Value;
        journal.UpdatedAt = DateTime.UtcNow;
        journal.UpdatedBy = actorId.Value;
        journal.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CANCEL",
            PermissionResources.GeneralJournal,
            journal.Id.ToString(),
            $"membatalkan General Journal {journal.Number}.",
            before,
            Snapshot(journal),
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(journal.Id, journal.Number);
    }

    public async Task<JournalEntryResult> ReverseAsync(
        ReverseJournalEntryCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(
                principal,
                PermissionResources.GeneralJournal,
                PermissionActions.Reverse))
        {
            return JournalEntryResult.Failure(
                "Tidak memiliki akses reversal General Journal.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }

        var original = await db.JournalEntries.SingleOrDefaultAsync(
            x => x.Id == command.JournalEntryId,
            cancellationToken);
        if (original is null)
        {
            return JournalEntryResult.Failure("General Journal tidak ditemukan.");
        }
        if (original.SourceType is JournalEntrySources.Operational or JournalEntrySources.Opening || original.ReversalOfJournalEntryId.HasValue)
            return JournalEntryResult.Failure("Koreksi jurnal operasional harus melalui dokumen sumber agar saldo dan outstanding tetap seimbang.");
        if (original.Version != command.BaseVersion)
        {
            return JournalEntryResult.Failure(
                $"General Journal sudah berubah. Version saat ini {original.Version}.");
        }
        if (original.Status != JournalEntryStatuses.Posted)
        {
            return JournalEntryResult.Failure(
                "Hanya General Journal Posted yang dapat direversal.");
        }
        if (original.ReversalJournalEntryId.HasValue)
        {
            return JournalEntryResult.Failure(
                "General Journal sudah memiliki reversal.");
        }
        var reason = Required(command.Reason, "Reason", 500);

        NormalizedHeader normalized;
        try
        {
            normalized = await NormalizeHeaderAsync(
                new CreateJournalEntryCommand(
                    original.BranchId,
                    command.ReversalDate,
                    command.ReversalDate,
                    original.CurrencyId,
                    $"REV-{original.Number}",
                    $"Reversal {original.Number}: {reason}",
                    null),
                cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return JournalEntryResult.Failure(exception.Message);
        }

        var originalLines = await db.JournalEntryLines.AsNoTracking()
            .Where(x => x.JournalEntryId == original.Id)
            .OrderBy(x => x.LineNumber)
            .ToListAsync(cancellationToken);
        if (originalLines.Count == 0)
        {
            return JournalEntryResult.Failure(
                "General Journal tidak memiliki line untuk direversal.");
        }

        var now = DateTime.UtcNow;
        var reversal = new JournalEntry
        {
            Number = await numberService.NextAsync(
                JournalEntryDocumentType,
                "GL",
                5),
            BranchId = normalized.BranchId,
            FiscalPeriodId = normalized.FiscalPeriodId,
            CurrencyId = normalized.CurrencyId,
            DocumentDate = normalized.DocumentDate,
            PostingDate = normalized.PostingDate,
            SourceType = JournalEntrySources.Reversal,
            SourceId = original.Id,
            SourceNumber = original.Number,
            ReferenceNumber = normalized.ReferenceNumber,
            Description = normalized.Description,
            Status = JournalEntryStatuses.Posted,
            ReversalOfJournalEntryId = original.Id,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value,
            PostedAt = now,
            PostedBy = actorId.Value
        };

        var reversalLines = originalLines.Select(line =>
            new JournalEntryLine
            {
                JournalEntryId = reversal.Id,
                LineNumber = line.LineNumber,
                FinanceAccountId = line.FinanceAccountId,
                DepartmentId = line.DepartmentId,
                BusinessPartnerId = line.BusinessPartnerId,
                ProductId = line.ProductId,
                CurrencyId = line.CurrencyId,
                DebitAmount = line.CreditAmount,
                CreditAmount = line.DebitAmount,
                ExchangeRateSnapshot = line.ExchangeRateSnapshot,
                BaseDebitAmount = line.BaseCreditAmount,
                BaseCreditAmount = line.BaseDebitAmount,
                Description = $"Reversal {original.Number}: {line.Description}",
                SourceLineId = line.Id,
                CreatedAt = now,
                CreatedBy = actorId.Value
            })
            .ToList();
        reversal.TotalDebit = reversalLines.Sum(x => x.BaseDebitAmount);
        reversal.TotalCredit = reversalLines.Sum(x => x.BaseCreditAmount);

        var before = Snapshot(original);
        original.Status = JournalEntryStatuses.Reversed;
        original.ReversalJournalEntryId = reversal.Id;
        original.ReversedAt = now;
        original.ReversedBy = actorId.Value;
        original.UpdatedAt = now;
        original.UpdatedBy = actorId.Value;
        original.Version++;
        db.JournalEntries.Add(reversal);
        db.JournalEntryLines.AddRange(reversalLines);
        await MarkAccountsPostedAsync(
            reversalLines.Select(x => x.FinanceAccountId),
            now,
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "REVERSE",
            PermissionResources.GeneralJournal,
            original.Id.ToString(),
            $"membuat reversal {reversal.Number} untuk General Journal {original.Number}.",
            before,
            new
            {
                Original = Snapshot(original),
                Reversal = Snapshot(reversal)
            },
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(reversal.Id, reversal.Number);
    }

    private async Task<JournalEntryResult> ChangeStatusAsync(
        Guid journalEntryId,
        long baseVersion,
        string expectedStatus,
        string targetStatus,
        ClaimsPrincipal principal,
        string action,
        CancellationToken cancellationToken)
    {
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return JournalEntryResult.Failure("Identitas actor tidak valid.");
        }
        var journal = await db.JournalEntries.SingleOrDefaultAsync(
            x => x.Id == journalEntryId,
            cancellationToken);
        if (journal is null)
        {
            return JournalEntryResult.Failure("General Journal tidak ditemukan.");
        }
        if (journal.Version != baseVersion)
        {
            return JournalEntryResult.Failure(
                $"General Journal sudah berubah. Version saat ini {journal.Version}.");
        }
        if (journal.Status != expectedStatus)
        {
            return JournalEntryResult.Failure(
                $"General Journal harus berstatus {expectedStatus}.");
        }

        if (targetStatus is JournalEntryStatuses.PendingApproval or
            JournalEntryStatuses.Approved or
            JournalEntryStatuses.Posted)
        {
            try { await new FxValuationService(db, permissionChecker, numberService, audit).ValidateSourceAccessAsync(journal, principal, action, cancellationToken); }
            catch(UnauthorizedAccessException) { return JournalEntryResult.Failure("Tidak memiliki akses ke data sumber, Field Access, atau scope cabang untuk memproses jurnal FX."); }
        }
        if (targetStatus is JournalEntryStatuses.PendingApproval or JournalEntryStatuses.Posted)
        {
            var balanceError = await BalancedErrorAsync(
                journal.Id,
                cancellationToken);
            if (balanceError is not null)
            {
                return JournalEntryResult.Failure(balanceError);
            }
        }
        if (targetStatus == JournalEntryStatuses.Posted)
        {
            try
            {
                await EnsurePostingPeriodOpenAsync(
                    journal.FiscalPeriodId,
                    journal.PostingDate,
                    cancellationToken);
            }
            catch (InvalidOperationException exception)
            {
                return JournalEntryResult.Failure(exception.Message);
            }
        }

        var before = Snapshot(journal);
        journal.Status = targetStatus;
        journal.UpdatedAt = DateTime.UtcNow;
        journal.UpdatedBy = actorId.Value;
        if (targetStatus == JournalEntryStatuses.PendingApproval)
        {
            journal.SubmittedAt = DateTime.UtcNow;
            journal.SubmittedBy = actorId.Value;
        }
        if (targetStatus == JournalEntryStatuses.Approved)
        {
            journal.ApprovedAt = DateTime.UtcNow;
            journal.ApprovedBy = actorId.Value;
        }
        if (targetStatus == JournalEntryStatuses.Posted)
        {
            journal.PostedAt = DateTime.UtcNow;
            journal.PostedBy = actorId.Value;
            await MarkAccountsPostedAsync(
                await db.JournalEntryLines.AsNoTracking()
                    .Where(x => x.JournalEntryId == journal.Id)
                    .Select(x => x.FinanceAccountId)
                    .ToListAsync(cancellationToken),
                journal.PostedAt.Value,
                cancellationToken);
        }
        journal.Version++;
        if (targetStatus == JournalEntryStatuses.PendingApproval && workflows is not null)
        {
            var workflowError = await workflows.StartAsync(PermissionResources.GeneralJournal, journal.Id, "journal", journal.Version,
                journal.Number, journal.TotalDebit, journal.CreatedBy, principal, cancellationToken);
            if (workflowError is not null) return JournalEntryResult.Failure(workflowError);
        }
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            action,
            PermissionResources.GeneralJournal,
            journal.Id.ToString(),
            $"{action.ToLowerInvariant()} General Journal {journal.Number}.",
            before,
            Snapshot(journal),
            cancellationToken: cancellationToken);
        return JournalEntryResult.Success(journal.Id, journal.Number);
    }

    private async Task<NormalizedHeader> NormalizeHeaderAsync(
        CreateJournalEntryCommand command,
        CancellationToken cancellationToken)
    {
        if (command.PostingDate < command.DocumentDate.AddYears(-1))
        {
            throw new InvalidOperationException(
                "Posting date terlalu jauh dari document date.");
        }
        if (!await db.Branches.AsNoTracking()
                .AnyAsync(
                    x => x.Id == command.BranchId &&
                         x.IsActive,
                    cancellationToken))
        {
            throw new InvalidOperationException("Branch tidak valid.");
        }
        if (command.CurrencyId.HasValue &&
            !await db.Currencies.AsNoTracking()
                .AnyAsync(
                    x => x.Id == command.CurrencyId.Value &&
                         x.IsActive,
                    cancellationToken))
        {
            throw new InvalidOperationException("Currency tidak valid.");
        }
        var fiscalPeriodId = await ResolveFiscalPeriodAsync(
            command.PostingDate,
            cancellationToken);
        await EnsurePostingPeriodOpenAsync(
            fiscalPeriodId,
            command.PostingDate,
            cancellationToken);
        return new NormalizedHeader(
            command.BranchId,
            fiscalPeriodId,
            command.CurrencyId,
            command.DocumentDate,
            command.PostingDate,
            Clean(command.ReferenceNumber, 70),
            Required(command.Description, "Description", 500),
            Clean(command.IdempotencyKey, 120));
    }

    private async Task<NormalizedLine> NormalizeLineAsync(
        AddJournalEntryLineCommand command,
        bool allowManualJournalOnly,
        CancellationToken cancellationToken)
    {
        var debit = NonNegative(command.DebitAmount, "Debit");
        var credit = NonNegative(command.CreditAmount, "Credit");
        if ((debit > 0m && credit > 0m) ||
            (debit == 0m && credit == 0m))
        {
            throw new InvalidOperationException(
                "Line wajib berisi salah satu dari Debit atau Credit.");
        }
        var rate = Positive(
            command.ExchangeRateSnapshot == 0m
                ? 1m
                : command.ExchangeRateSnapshot,
            "Exchange Rate Snapshot");

        var account = await db.FinanceAccounts.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == command.FinanceAccountId &&
                     x.Status == FinanceAccountStatuses.Active &&
                     x.IsPostable &&
                     !x.IsDeleted,
                cancellationToken);
        if (account is null)
        {
            throw new InvalidOperationException(
                "Finance Account harus aktif dan postable.");
        }
        if (allowManualJournalOnly && !account.AllowManualJournal)
        {
            throw new InvalidOperationException(
                "Finance Account tidak memperbolehkan manual journal.");
        }
        if (account.CurrencyId.HasValue &&
            command.CurrencyId.HasValue &&
            account.CurrencyId.Value != command.CurrencyId.Value)
        {
            throw new InvalidOperationException(
                "Currency line tidak cocok dengan currency Finance Account.");
        }
        if (command.DepartmentId.HasValue &&
            !await db.Departments.AsNoTracking().AnyAsync(
                x => x.Id == command.DepartmentId.Value &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Department tidak valid.");
        }
        if (command.BusinessPartnerId.HasValue &&
            !await db.BusinessPartners.AsNoTracking().AnyAsync(
                x => x.Id == command.BusinessPartnerId.Value &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException(
                "Business Partner tidak valid.");
        }
        if (command.ProductId.HasValue &&
            !await db.Products.AsNoTracking().AnyAsync(
                x => x.Id == command.ProductId.Value &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Product tidak valid.");
        }
        if (command.CurrencyId.HasValue &&
            !await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId.Value &&
                     x.IsActive,
                cancellationToken))
        {
            throw new InvalidOperationException("Currency line tidak valid.");
        }

        return new NormalizedLine(
            command.FinanceAccountId,
            command.DepartmentId,
            command.BusinessPartnerId,
            command.ProductId,
            command.CurrencyId ?? account.CurrencyId,
            debit,
            credit,
            rate,
            decimal.Round(debit * rate, 4),
            decimal.Round(credit * rate, 4),
            Clean(command.Description, 500));
    }

    private async Task<Guid> ResolveFiscalPeriodAsync(
        DateOnly postingDate,
        CancellationToken cancellationToken)
    {
        var period = await db.FiscalPeriods.AsNoTracking()
            .Where(x => x.StartDate <= postingDate &&
                        x.EndDate >= postingDate)
            .OrderBy(x => x.PeriodNo)
            .Select(x => new { x.Id })
            .FirstOrDefaultAsync(cancellationToken);
        if (period is null)
        {
            throw new InvalidOperationException(
                "Fiscal Period untuk posting date tidak ditemukan.");
        }
        return period.Id;
    }

    private async Task EnsurePostingPeriodOpenAsync(
        Guid fiscalPeriodId,
        DateOnly postingDate,
        CancellationToken cancellationToken)
    {
        var period = await db.FiscalPeriods.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == fiscalPeriodId,
                cancellationToken);
        if (period is null)
        {
            throw new InvalidOperationException("Fiscal Period tidak valid.");
        }
        var lockRow = await db.FiscalPeriodModuleLocks.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.FiscalPeriodId == fiscalPeriodId &&
                     x.Module == FiscalModules.Finance,
                cancellationToken);
        var moduleStatus = lockRow?.Status ?? period.Status;
        if (period.Status == FiscalPeriodStatuses.HardClosed ||
            moduleStatus == FiscalPeriodStatuses.HardClosed)
        {
            throw new InvalidOperationException(
                "Fiscal Period Finance sudah HardClosed.");
        }
        if (period.Status == FiscalPeriodStatuses.SoftClosed ||
            moduleStatus == FiscalPeriodStatuses.SoftClosed)
        {
            var hasException = await db.FiscalPostingExceptions.AsNoTracking()
                .AnyAsync(
                    x => x.FiscalPeriodId == fiscalPeriodId &&
                         x.Module == FiscalModules.Finance &&
                         x.PostingDate == postingDate,
                    cancellationToken);
            if (!hasException)
            {
                throw new InvalidOperationException(
                    "Fiscal Period Finance SoftClosed membutuhkan posting exception.");
            }
        }
    }

    private async Task<string?> BalancedErrorAsync(
        Guid journalEntryId,
        CancellationToken cancellationToken)
    {
        var totals = await db.JournalEntryLines.AsNoTracking()
            .Where(x => x.JournalEntryId == journalEntryId)
            .GroupBy(_ => 1)
            .Select(x => new
            {
                Count = x.Count(),
                Debit = x.Sum(line => line.BaseDebitAmount),
                Credit = x.Sum(line => line.BaseCreditAmount)
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (totals is null || totals.Count < 2)
        {
            return "General Journal wajib memiliki minimal dua line.";
        }
        if (totals.Debit <= 0m || totals.Credit <= 0m)
        {
            return "General Journal wajib memiliki debit dan credit.";
        }
        if (totals.Debit != totals.Credit)
        {
            return
                $"General Journal belum balance. Debit {totals.Debit:N2}, Credit {totals.Credit:N2}.";
        }
        var journal = await db.JournalEntries.SingleAsync(
            x => x.Id == journalEntryId,
            cancellationToken);
        journal.TotalDebit = totals.Debit;
        journal.TotalCredit = totals.Credit;
        return null;
    }

    private async Task MarkAccountsPostedAsync(
        IEnumerable<Guid> accountIds,
        DateTime postedAt,
        CancellationToken cancellationToken)
    {
        var ids = accountIds.Distinct().ToArray();
        if (ids.Length == 0)
        {
            return;
        }
        var accounts = await db.FinanceAccounts
            .Where(x => ids.Contains(x.Id))
            .ToListAsync(cancellationToken);
        foreach (var account in accounts.Where(x => !x.HasPostedActivity))
        {
            account.HasPostedActivity = true;
            account.FirstPostedAt = postedAt;
            account.UpdatedAt = postedAt;
            account.Version++;
        }
    }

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

    private static object Snapshot(JournalEntry journal) => new
    {
        journal.Id,
        journal.Number,
        journal.BranchId,
        journal.FiscalPeriodId,
        journal.CurrencyId,
        journal.DocumentDate,
        journal.PostingDate,
        journal.SourceType,
        journal.SourceId,
        journal.SourceNumber,
        journal.ReferenceNumber,
        journal.Description,
        journal.Status,
        journal.TotalDebit,
        journal.TotalCredit,
        journal.ReversalOfJournalEntryId,
        journal.ReversalJournalEntryId,
        journal.Version
    };

    private static object Snapshot(JournalEntryLine line) => new
    {
        line.Id,
        line.JournalEntryId,
        line.LineNumber,
        line.FinanceAccountId,
        line.DepartmentId,
        line.BusinessPartnerId,
        line.ProductId,
        line.CurrencyId,
        line.DebitAmount,
        line.CreditAmount,
        line.ExchangeRateSnapshot,
        line.BaseDebitAmount,
        line.BaseCreditAmount,
        line.Description
    };

    private sealed record NormalizedHeader(
        Guid BranchId,
        Guid FiscalPeriodId,
        Guid? CurrencyId,
        DateOnly DocumentDate,
        DateOnly PostingDate,
        string? ReferenceNumber,
        string Description,
        string? IdempotencyKey);

    private sealed record NormalizedLine(
        Guid FinanceAccountId,
        Guid? DepartmentId,
        Guid? BusinessPartnerId,
        Guid? ProductId,
        Guid? CurrencyId,
        decimal DebitAmount,
        decimal CreditAmount,
        decimal ExchangeRateSnapshot,
        decimal BaseDebitAmount,
        decimal BaseCreditAmount,
        string? Description);
}
