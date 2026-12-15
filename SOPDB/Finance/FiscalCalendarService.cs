using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Finance;
using SOPMODEL.Entities.Inventory;
using SOPMODEL.Entities.Sales;
using SOPMODEL.Entities.Workflow;

namespace SOPDB.Finance;

public sealed class FiscalCalendarService(
    ApplicationDbContext db,
    IPermissionChecker permissions,
    MasterCodeService codes,
    TransactionNumberService taskNumbers,
    AuditService audit) : IFiscalCalendarService
{
    public async Task<MasterMutationResult> CreateYearAsync(
        ClaimsPrincipal principal, CreateFiscalYearCommand command,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.Create))
                return Fail("Tidak memiliki akses membuat Fiscal Year.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            if (!FiscalCalendarTypes.All.Contains(command.CalendarType))
                return Fail("Calendar Type tidak valid.");
            if (command.EndDate < command.StartDate)
                return Fail("End Date tidak boleh sebelum Start Date.");
            if (await db.FiscalYears.AnyAsync(x => !x.IsDeleted &&
                    x.StartDate <= command.EndDate &&
                    command.StartDate <= x.EndDate, cancellationToken))
                return Fail("Rentang Fiscal Year bertumpuk dengan tahun lain.");
            var name = Required(command.Name, "Nama", 100);
            var reference = Optional(command.ReferenceCode, 100);
            if (reference is not null && await db.FiscalYears.AnyAsync(
                    x => x.ReferenceCode == reference, cancellationToken))
                return Fail("Reference Code sudah digunakan.");

            var now = DateTime.UtcNow;
            var year = new FiscalYear
            {
                Code = await codes.NextCodeAsync(PermissionResources.FiscalPeriod, "FY", 4),
                ReferenceCode = reference,
                Name = name,
                CalendarType = command.CalendarType,
                StartDate = command.StartDate,
                EndDate = command.EndDate,
                CreatedAt = now,
                CreatedBy = actor.Value,
                UpdatedAt = now,
                UpdatedBy = actor.Value
            };
            var ranges = Generate(command.CalendarType, command.StartDate, command.EndDate);
            db.FiscalYears.Add(year);
            AddPeriods(year, ranges, actor.Value, now);

            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "CREATE", PermissionResources.FiscalPeriod,
                year.Id.ToString(), $"membuat {year.Code} dengan {ranges.Count} period Draft.",
                cancellationToken: cancellationToken);
            return Ok(year.Id, year.Code, year.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> OpenYearAsync(
        ClaimsPrincipal principal, Guid fiscalYearId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
            return Fail("Tidak memiliki akses membuka Fiscal Year.");
        var actor = Actor(principal);
        var year = await db.FiscalYears.SingleOrDefaultAsync(
            x => x.Id == fiscalYearId && !x.IsDeleted, cancellationToken);
        if (year is null) return Fail("Fiscal Year tidak ditemukan.");
        if (year.Version != expectedVersion) return Conflict("Fiscal Year", year.Version);
        if (year.Status != FiscalYearStatuses.Draft)
            return Fail("Hanya Draft Fiscal Year yang dapat dibuka.");
        var periods = await db.FiscalPeriods.Where(x => x.FiscalYearId == year.Id)
            .OrderBy(x => x.PeriodNo).ToListAsync(cancellationToken);
        var error = ValidateCoverage(year, periods);
        if (error is not null) return Fail(error);

        year.Status = FiscalYearStatuses.Open;
        year.UpdatedAt = DateTime.UtcNow;
        year.UpdatedBy = actor ?? year.UpdatedBy;
        year.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "OPEN", PermissionResources.FiscalPeriod,
            year.Id.ToString(), $"membuka Fiscal Year {year.Code}.",
            cancellationToken: cancellationToken);
        return Ok(year.Id, year.Code, year.Version);
    }

    public async Task<MasterMutationResult> CloseYearAsync(
        ClaimsPrincipal principal, CloseFiscalYearCommand command,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.Post))
                return Fail("Tidak memiliki akses closing Fiscal Year.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            var reason = Required(command.Reason, "Alasan closing", 2000);
            var year = await db.FiscalYears.SingleOrDefaultAsync(
                x => x.Id == command.FiscalYearId && !x.IsDeleted, cancellationToken);
            if (year is null) return Fail("Fiscal Year tidak ditemukan.");
            if (year.Version != command.ExpectedVersion)
                return Conflict("Fiscal Year", year.Version);
            if (year.Status != FiscalYearStatuses.Open)
                return Fail("Hanya Fiscal Year Open yang dapat ditutup.");

            var periods = await db.FiscalPeriods
                .Where(x => x.FiscalYearId == year.Id)
                .OrderBy(x => x.PeriodNo)
                .ToListAsync(cancellationToken);
            var locks = await db.FiscalPeriodModuleLocks
                .Where(x => periods.Select(period => period.Id).Contains(x.FiscalPeriodId))
                .ToListAsync(cancellationToken);
            if (periods.Count == 0 ||
                locks.Count != periods.Count * FiscalModules.All.Length ||
                locks.Any(x => x.Status != FiscalPeriodStatuses.HardClosed))
            {
                return Fail("Seluruh Fiscal Period dan module lock wajib HardClosed sebelum Fiscal Year ditutup.");
            }

            var issues = new List<FiscalClosingChecklistIssue>();
            foreach (var period in periods)
            {
                foreach (var module in FiscalModules.All)
                {
                    issues.AddRange(await EvaluateClosingChecklistAsync(
                        period.Id, module, cancellationToken));
                }
            }
            if (issues.Count > 0)
            {
                await CreateClosingTasksAsync(principal, periods[0], actor.Value,
                    issues, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                return Fail("Checklist closing Fiscal Year belum bersih.");
            }

            year.Status = FiscalYearStatuses.Closed;
            year.ClosedAt = DateTime.UtcNow;
            year.ClosedBy = actor.Value;
            year.UpdatedAt = DateTime.UtcNow;
            year.UpdatedBy = actor.Value;
            year.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "CLOSE_YEAR",
                PermissionResources.FiscalPeriod, year.Id.ToString(),
                $"menutup Fiscal Year {year.Code}. {reason}",
                cancellationToken: cancellationToken);
            return Ok(year.Id, year.Code, year.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> SoftDeleteYearAsync(
        ClaimsPrincipal principal, Guid fiscalYearId, long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete) ||
            !await IsAdministratorAsync(principal, cancellationToken))
            return Fail("Hanya Administrator yang dapat mengarsipkan Draft Fiscal Year.");
        var actor = Actor(principal);
        if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
        var year = await db.FiscalYears.SingleOrDefaultAsync(
            x => x.Id == fiscalYearId && !x.IsDeleted, cancellationToken);
        if (year is null) return Fail("Fiscal Year tidak ditemukan.");
        if (year.Version != expectedVersion) return Conflict("Fiscal Year", year.Version);
        if (year.Status != FiscalYearStatuses.Draft)
            return Fail("Fiscal Year yang pernah dibuka tidak boleh dihapus.");
        year.IsDeleted = true;
        year.DeletedAt = DateTime.UtcNow;
        year.DeletedBy = actor.Value;
        year.UpdatedAt = DateTime.UtcNow;
        year.UpdatedBy = actor.Value;
        year.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "DELETE", PermissionResources.FiscalPeriod,
            year.Id.ToString(), $"mengarsipkan Draft Fiscal Year {year.Code}.",
            cancellationToken: cancellationToken);
        return Ok(year.Id, year.Code, year.Version);
    }

    public async Task<MasterMutationResult> CreatePeriodAsync(
        ClaimsPrincipal principal, CreateFiscalPeriodCommand command,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.Create))
                return Fail("Tidak memiliki akses menambah Fiscal Period.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            var year = await db.FiscalYears.SingleOrDefaultAsync(
                x => x.Id == command.FiscalYearId && !x.IsDeleted,
                cancellationToken);
            if (year is null) return Fail("Fiscal Year tidak ditemukan.");
            if (year.Version != command.ExpectedFiscalYearVersion)
                return Conflict("Fiscal Year", year.Version);
            if (year.Status != FiscalYearStatuses.Draft)
                return Fail("Fiscal Period hanya dapat ditambah saat Fiscal Year masih Draft.");
            ValidatePeriodDates(command.StartDate, command.EndDate);
            if (await OverlapsExistingPeriodAsync(year.Id, null, command.StartDate,
                    command.EndDate, cancellationToken))
                return Fail("Rentang Fiscal Period bertumpuk dengan period lain.");

            var usedNumbers = await db.FiscalPeriods
                .Where(x => x.FiscalYearId == year.Id)
                .Select(x => x.PeriodNo).ToListAsync(cancellationToken);
            var nextNo = 1;
            while (usedNumbers.Contains(nextNo)) nextNo++;
            var now = DateTime.UtcNow;
            var period = new FiscalPeriod
            {
                FiscalYearId = year.Id,
                PeriodNo = nextNo,
                Name = Required(command.Name, "Nama period", 100),
                StartDate = command.StartDate,
                EndDate = command.EndDate,
                CreatedAt = now,
                CreatedBy = actor.Value,
                UpdatedAt = now,
                UpdatedBy = actor.Value
            };
            db.FiscalPeriods.Add(period);
            AddLocks(period.Id, actor.Value, now);
            year.UpdatedAt = now;
            year.UpdatedBy = actor.Value;
            year.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "CREATE_PERIOD",
                PermissionResources.FiscalPeriod, period.Id.ToString(),
                $"menambah {PeriodCode(year.Code, period.PeriodNo)}.",
                cancellationToken: cancellationToken);
            return Ok(period.Id, PeriodCode(year.Code, period.PeriodNo), period.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> UpdatePeriodAsync(
        ClaimsPrincipal principal, UpdateFiscalPeriodCommand command,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.Edit))
                return Fail("Tidak memiliki akses mengubah Fiscal Period.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            var period = await db.FiscalPeriods.SingleOrDefaultAsync(
                x => x.Id == command.FiscalPeriodId, cancellationToken);
            if (period is null) return Fail("Fiscal Period tidak ditemukan.");
            if (period.Version != command.ExpectedVersion)
                return Conflict("Fiscal Period", period.Version);
            var year = await db.FiscalYears.SingleAsync(
                x => x.Id == period.FiscalYearId && !x.IsDeleted, cancellationToken);
            if (year.Status != FiscalYearStatuses.Draft)
                return Fail("Fiscal Period hanya dapat diubah saat Fiscal Year masih Draft.");
            ValidatePeriodDates(command.StartDate, command.EndDate);
            if (await OverlapsExistingPeriodAsync(year.Id, period.Id,
                    command.StartDate, command.EndDate, cancellationToken))
                return Fail("Rentang Fiscal Period bertumpuk dengan period lain.");

            period.Name = Required(command.Name, "Nama period", 100);
            period.StartDate = command.StartDate;
            period.EndDate = command.EndDate;
            period.UpdatedAt = DateTime.UtcNow;
            period.UpdatedBy = actor.Value;
            period.Version++;
            year.UpdatedAt = DateTime.UtcNow;
            year.UpdatedBy = actor.Value;
            year.Version++;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "UPDATE_PERIOD",
                PermissionResources.FiscalPeriod, period.Id.ToString(),
                $"mengubah {PeriodCode(year.Code, period.PeriodNo)}.",
                cancellationToken: cancellationToken);
            return Ok(period.Id, PeriodCode(year.Code, period.PeriodNo), period.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> DeletePeriodAsync(
        ClaimsPrincipal principal, DeleteFiscalPeriodCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
            return Fail("Tidak memiliki akses menghapus Fiscal Period.");
        var actor = Actor(principal);
        if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
        var period = await db.FiscalPeriods.SingleOrDefaultAsync(
            x => x.Id == command.FiscalPeriodId, cancellationToken);
        if (period is null) return Fail("Fiscal Period tidak ditemukan.");
        if (period.Version != command.ExpectedVersion)
            return Conflict("Fiscal Period", period.Version);
        var year = await db.FiscalYears.SingleAsync(
            x => x.Id == period.FiscalYearId && !x.IsDeleted, cancellationToken);
        if (year.Status != FiscalYearStatuses.Draft)
            return Fail("Fiscal Period hanya dapat dihapus saat Fiscal Year masih Draft.");
        var locks = await db.FiscalPeriodModuleLocks
            .Where(x => x.FiscalPeriodId == period.Id)
            .ToListAsync(cancellationToken);
        await using var transaction = db.Database.IsRelational()
            ? await db.Database.BeginTransactionAsync(cancellationToken) : null;
        var before = new { Period = period.Id, period.PeriodNo, period.StartDate, period.EndDate,
            period.Version, LockIds = locks.Select(x => x.Id).ToArray() };
        var now = DateTime.UtcNow;
        period.IsDeleted = true;
        period.DeletedAt = now;
        period.DeletedBy = actor.Value;
        period.ArchiveKey = period.Id;
        period.UpdatedAt = now;
        period.UpdatedBy = actor.Value;
        period.Version++;
        foreach (var item in locks)
        {
            item.IsDeleted = true;
            item.DeletedAt = now;
            item.DeletedBy = actor.Value;
            item.UpdatedAt = now;
            item.UpdatedBy = actor.Value;
            item.Version++;
        }
        year.UpdatedAt = now;
        year.UpdatedBy = actor.Value;
        year.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "DELETE_PERIOD",
            PermissionResources.FiscalPeriod, year.Id.ToString(),
            $"menghapus {PeriodCode(year.Code, period.PeriodNo)} dari {year.Code}.",
            before, new { Period = period.Id, period.IsDeleted, period.DeletedAt, period.DeletedBy,
                period.Version, LockIds = locks.Select(x => x.Id).ToArray() },
            cancellationToken: cancellationToken);
        if (transaction is not null) await transaction.CommitAsync(cancellationToken);
        return Ok(year.Id, year.Code, year.Version);
    }

    public async Task<MasterMutationResult> ChangeModuleLockAsync(
        ClaimsPrincipal principal, ChangeFiscalModuleLockCommand command,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.Edit))
                return Fail("Tidak memiliki akses menutup Fiscal Period.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            if (command.TargetStatus is not FiscalPeriodStatuses.SoftClosed and
                not FiscalPeriodStatuses.HardClosed)
                return Fail("Target status close tidak valid.");
            var reason = Required(command.Reason, "Alasan closing", 2000);
            var item = await db.FiscalPeriodModuleLocks.SingleOrDefaultAsync(
                x => x.Id == command.LockId, cancellationToken);
            if (item is null) return Fail("Module lock tidak ditemukan.");
            if (item.Version != command.ExpectedVersion) return Conflict("Module lock", item.Version);
            if (!FiscalModules.All.Contains(item.Module))
                return Fail("Module lock tidak valid.");
            if (FiscalPeriodStatuses.Rank(command.TargetStatus) <=
                FiscalPeriodStatuses.Rank(item.Status))
                return Fail("Module lock hanya dapat bergerak ke status lebih restriktif.");
            var period = await db.FiscalPeriods.SingleAsync(
                x => x.Id == item.FiscalPeriodId, cancellationToken);
            var year = await db.FiscalYears.SingleAsync(
                x => x.Id == period.FiscalYearId && !x.IsDeleted, cancellationToken);
            if (year.Status != FiscalYearStatuses.Open)
                return Fail("Module lock hanya dapat ditutup saat Fiscal Year Open.");

            var issues = (await EvaluateClosingChecklistAsync(
                period.Id, item.Module, cancellationToken)).ToList();
            if (issues.Count > 0)
            {
                await CreateClosingTasksAsync(principal, period, actor.Value,
                    issues, cancellationToken);
                await db.SaveChangesAsync(cancellationToken);
                await audit.WriteAsync(principal, "CLOSE_MODULE_BLOCKED",
                    PermissionResources.FiscalPeriod, period.Id.ToString(),
                    $"closing module {item.Module} tertahan oleh {issues.Count} checklist issue.",
                    cancellationToken: cancellationToken);
                return Fail("Checklist closing belum bersih: " +
                            string.Join("; ", issues.Select(x => x.Title)));
            }

            item.Status = command.TargetStatus;
            item.Reason = reason;
            item.ClosedAt = DateTime.UtcNow;
            item.ClosedBy = actor.Value;
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = actor.Value;
            item.Version++;
            await UpdatePeriodStatusAsync(item.FiscalPeriodId, actor.Value,
                reason, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "CLOSE_MODULE",
                PermissionResources.FiscalPeriod, item.FiscalPeriodId.ToString(),
                $"mengubah module {item.Module} menjadi {item.Status}.",
                cancellationToken: cancellationToken);
            return Ok(item.Id, item.Module, item.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> RequestReopenAsync(
        ClaimsPrincipal principal, Guid lockId, long expectedVersion, string reason,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await CanAsync(principal, PermissionActions.RequestRevision))
                return Fail("Tidak memiliki akses meminta reopen.");
            var actor = Actor(principal);
            if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
            var normalizedReason = Required(reason, "Alasan reopen", 2000);
            var item = await db.FiscalPeriodModuleLocks.SingleOrDefaultAsync(
                x => x.Id == lockId, cancellationToken);
            if (item is null) return Fail("Module lock tidak ditemukan.");
            if (item.Version != expectedVersion) return Conflict("Module lock", item.Version);
            if (item.Status == FiscalPeriodStatuses.Open) return Fail("Module sudah Open.");
            if (await db.FiscalPeriodReopenRequests.AnyAsync(x =>
                    x.FiscalPeriodModuleLockId == lockId &&
                    x.Status == FiscalReopenStatuses.PendingApproval, cancellationToken))
                return Fail("Masih ada permintaan reopen Pending Approval.");
            var request = new FiscalPeriodReopenRequest
            {
                FiscalPeriodModuleLockId = lockId,
                FromStatus = item.Status,
                Reason = normalizedReason,
                RequestedBy = actor.Value
            };
            db.Add(request);
            await NotifyAdministratorsAsync(
                "FISCAL_REOPEN_REQUEST",
                "Permintaan reopen Fiscal Period",
                $"Module {item.Module} membutuhkan approval reopen.",
                NotificationSeverities.Warning,
                item.FiscalPeriodId,
                $"fiscal-reopen-request:{request.Id}",
                cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(principal, "REQUEST_REOPEN",
                PermissionResources.FiscalPeriod, item.FiscalPeriodId.ToString(),
                $"meminta reopen module {item.Module}.",
                cancellationToken: cancellationToken);
            return Ok(request.Id, item.Module, request.Version);
        }
        catch (InvalidOperationException exception)
        {
            return Fail(exception.Message);
        }
    }

    public async Task<MasterMutationResult> DecideReopenAsync(
        ClaimsPrincipal principal, Guid requestId, long expectedVersion,
        bool approve, string? note, CancellationToken cancellationToken = default)
    {
        if (!await IsAdministratorAsync(principal, cancellationToken) ||
            !await CanAsync(principal, approve ? PermissionActions.Approve : PermissionActions.Reject))
            return Fail("Reopen hanya dapat diputuskan Administrator.");
        var actor = Actor(principal);
        if (!actor.HasValue) return Fail("Identitas actor tidak valid.");
        var request = await db.FiscalPeriodReopenRequests.SingleOrDefaultAsync(
            x => x.Id == requestId, cancellationToken);
        if (request is null) return Fail("Permintaan reopen tidak ditemukan.");
        if (request.Version != expectedVersion) return Conflict("Permintaan reopen", request.Version);
        if (request.Status != FiscalReopenStatuses.PendingApproval)
            return Fail("Permintaan reopen sudah diputuskan.");
        var item = await db.FiscalPeriodModuleLocks.SingleAsync(
            x => x.Id == request.FiscalPeriodModuleLockId, cancellationToken);
        var period = await db.FiscalPeriods.SingleAsync(
            x => x.Id == item.FiscalPeriodId, cancellationToken);
        var year = await db.FiscalYears.SingleAsync(
            x => x.Id == period.FiscalYearId && !x.IsDeleted, cancellationToken);

        request.Status = approve ? FiscalReopenStatuses.Approved : FiscalReopenStatuses.Rejected;
        request.DecidedAt = DateTime.UtcNow;
        request.DecidedBy = actor.Value;
        request.DecisionNote = Optional(note, 2000);
        request.Version++;
        if (approve)
        {
            item.Status = request.TargetStatus;
            item.Reason = request.Reason;
            item.ClosedAt = null;
            item.ClosedBy = null;
            item.UpdatedAt = DateTime.UtcNow;
            item.UpdatedBy = actor.Value;
            item.Version++;
            if (year.Status == FiscalYearStatuses.Closed)
            {
                year.Status = FiscalYearStatuses.Open;
                year.ClosedAt = null;
                year.ClosedBy = null;
                year.UpdatedAt = DateTime.UtcNow;
                year.UpdatedBy = actor.Value;
                year.Version++;
            }
            await UpdatePeriodStatusAsync(item.FiscalPeriodId, actor.Value,
                request.Reason, cancellationToken);
        }
        await AddNotificationAsync(
            request.RequestedBy,
            approve ? "FISCAL_REOPEN_APPROVED" : "FISCAL_REOPEN_REJECTED",
            approve ? "Reopen Fiscal Period disetujui" : "Reopen Fiscal Period ditolak",
            $"Module {item.Module} status {request.Status}.",
            approve ? NotificationSeverities.Success : NotificationSeverities.Warning,
            period.Id,
            $"fiscal-reopen-decision:{request.Id}:{request.RequestedBy}",
            cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, approve ? "APPROVE_REOPEN" : "REJECT_REOPEN",
            PermissionResources.FiscalPeriod, item.FiscalPeriodId.ToString(),
            $"{(approve ? "menyetujui" : "menolak")} reopen module {item.Module}.",
            cancellationToken: cancellationToken);
        return Ok(request.Id, item.Module, request.Version);
    }

    public async Task<FiscalClosingChecklistResult> ValidateClosingChecklistAsync(
        Guid fiscalPeriodId, string module,
        CancellationToken cancellationToken = default)
    {
        var issues = await EvaluateClosingChecklistAsync(
            fiscalPeriodId, module, cancellationToken);
        return new FiscalClosingChecklistResult(issues.Count == 0, issues);
    }

    public async Task<FiscalPostingCheckResult> CheckPostingAsync(
        ClaimsPrincipal principal, FiscalPostingCheckRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!FiscalModules.All.Contains(request.Module))
                return PostingFail("Module posting tidak valid.");
            var row = await (from period in db.FiscalPeriods.AsNoTracking()
                             join year in db.FiscalYears.AsNoTracking()
                                 on period.FiscalYearId equals year.Id
                             join item in db.FiscalPeriodModuleLocks.AsNoTracking()
                                 on period.Id equals item.FiscalPeriodId
                             where !year.IsDeleted &&
                                   year.Status == FiscalYearStatuses.Open &&
                                   period.StartDate <= request.PostingDate &&
                                   request.PostingDate <= period.EndDate &&
                                   item.Module == request.Module
                             select new { Period = period, Lock = item })
                .SingleOrDefaultAsync(cancellationToken);
            if (row is null)
                return PostingFail("Fiscal Period Open tidak ditemukan untuk tanggal posting.");
            if (row.Lock.Status == FiscalPeriodStatuses.HardClosed)
                return PostingFail("Fiscal Period HardClosed menolak seluruh posting.");
            if (row.Lock.Status == FiscalPeriodStatuses.SoftClosed)
            {
                if (!request.HasSoftCloseOverride ||
                    string.IsNullOrWhiteSpace(request.OverrideReason))
                    return PostingFail("Fiscal Period SoftClosed memerlukan permission override dan alasan.");
                if (!await CanAsync(principal, PermissionActions.Post))
                    return PostingFail("Permission Post Fiscal Period diperlukan untuk override SoftClosed.");
                var actor = Actor(principal);
                if (!actor.HasValue) return PostingFail("Identitas actor tidak valid.");
                var reason = Required(request.OverrideReason, "Alasan override", 2000);
                db.FiscalPostingExceptions.Add(new FiscalPostingException
                {
                    FiscalPeriodId = row.Period.Id,
                    Module = request.Module,
                    PostingDate = request.PostingDate,
                    Reason = reason,
                    Resource = Optional(request.Resource, 50),
                    EntityId = request.EntityId,
                    CreatedBy = actor.Value
                });
                await db.SaveChangesAsync(cancellationToken);
                await audit.WriteAsync(principal, "POSTING_SOFTCLOSE_OVERRIDE",
                    PermissionResources.FiscalPeriod, row.Period.Id.ToString(),
                    $"override posting SoftClosed module {request.Module}: {reason}",
                    cancellationToken: cancellationToken);
                return new FiscalPostingCheckResult(
                    true, row.Period.Id, row.Period.Name, row.Lock.Status,
                    true, null);
            }
            return new FiscalPostingCheckResult(
                true, row.Period.Id, row.Period.Name, row.Lock.Status,
                false, null);
        }
        catch (InvalidOperationException exception)
        {
            return PostingFail(exception.Message);
        }
    }

    private void AddPeriods(
        FiscalYear year, IReadOnlyList<PeriodRange> ranges,
        Guid actor, DateTime now)
    {
        foreach (var range in ranges)
        {
            var period = new FiscalPeriod
            {
                FiscalYearId = year.Id,
                PeriodNo = range.Number,
                Name = $"Period {range.Number:00}",
                StartDate = range.Start,
                EndDate = range.End,
                CreatedAt = now,
                CreatedBy = actor,
                UpdatedAt = now,
                UpdatedBy = actor
            };
            db.FiscalPeriods.Add(period);
            AddLocks(period.Id, actor, now);
        }
    }

    private void AddLocks(Guid periodId, Guid actor, DateTime now)
    {
        foreach (var module in FiscalModules.All)
        {
            db.FiscalPeriodModuleLocks.Add(new FiscalPeriodModuleLock
            {
                FiscalPeriodId = periodId,
                Module = module,
                UpdatedAt = now,
                UpdatedBy = actor
            });
        }
    }

    private async Task<IReadOnlyList<FiscalClosingChecklistIssue>>
        EvaluateClosingChecklistAsync(
            Guid fiscalPeriodId, string module,
            CancellationToken cancellationToken)
    {
        if (!FiscalModules.All.Contains(module))
            throw new InvalidOperationException("Module closing tidak valid.");
        var period = await db.FiscalPeriods.AsNoTracking().SingleOrDefaultAsync(
            x => x.Id == fiscalPeriodId, cancellationToken);
        if (period is null)
            throw new InvalidOperationException("Fiscal Period tidak ditemukan.");
        var issues = new List<FiscalClosingChecklistIssue>();
        var start = BusinessDateClock.CalendarDateUtc(period.StartDate.ToDateTime(TimeOnly.MinValue));
        var end = BusinessDateClock.CalendarDateUtc(period.EndDate.AddDays(1).ToDateTime(TimeOnly.MinValue));
        var openDocumentStatuses = new[] { "Draft", "Pending", "Open" };
        var openCountStatuses = new[] { "Draft", "Counting", "Open" };

        if (module == FiscalModules.Sales)
        {
            var openQuotes = await db.Quotations.CountAsync(x =>
                x.QuotationDate >= start &&
                x.QuotationDate < end &&
                x.Status != "Approved" &&
                x.Status != "Rejected" &&
                x.Status != "Cancelled",
                cancellationToken);
            var openOrders = await db.SalesOrders.CountAsync(x =>
                x.OrderDate >= start &&
                x.OrderDate < end &&
                openDocumentStatuses.Contains(x.Status),
                cancellationToken);
            var count = openQuotes + openOrders;
            if (count > 0)
            {
                issues.Add(new FiscalClosingChecklistIssue(
                    module, FiscalClosingChecklistKeys.Subledger,
                    "Sales subledger belum selesai", count,
                    $"{count} quotation/order sales pada period ini masih membutuhkan penyelesaian."));
            }
        }

        if (module == FiscalModules.Inventory)
        {
            var openTransfers = await db.InventoryTransfers.CountAsync(x =>
                x.TransferDate >= period.StartDate &&
                x.TransferDate <= period.EndDate &&
                openDocumentStatuses.Contains(x.Status),
                cancellationToken);
            var openAdjustments = await db.InventoryAdjustments.CountAsync(x =>
                x.AdjustmentDate >= period.StartDate &&
                x.AdjustmentDate <= period.EndDate &&
                openDocumentStatuses.Contains(x.Status),
                cancellationToken);
            var openCounts = await db.InventoryStockCounts.CountAsync(x =>
                x.CountDate >= period.StartDate &&
                x.CountDate <= period.EndDate &&
                openCountStatuses.Contains(x.Status),
                cancellationToken);
            var count = openTransfers + openAdjustments + openCounts;
            if (count > 0)
            {
                issues.Add(new FiscalClosingChecklistIssue(
                    module, FiscalClosingChecklistKeys.Inventory,
                    "Inventory document belum selesai", count,
                    $"{count} transfer/adjustment/stock count pada period ini masih terbuka."));
            }
        }

        if (module == FiscalModules.Finance)
        {
            var unresolvedTasks = await db.WorkTasks.CountAsync(x =>
                x.Resource == PermissionResources.FiscalPeriod &&
                x.EntityId == fiscalPeriodId &&
                x.Status != TaskStatuses.Done &&
                x.Status != TaskStatuses.Cancelled,
                cancellationToken);
            if (unresolvedTasks > 0)
            {
                issues.Add(new FiscalClosingChecklistIssue(
                    module, FiscalClosingChecklistKeys.UnresolvedTask,
                    "Masih ada closing task terbuka", unresolvedTasks,
                    $"{unresolvedTasks} task closing Fiscal Period belum selesai."));
            }
        }

        return issues;
    }

    private async Task CreateClosingTasksAsync(
        ClaimsPrincipal principal, FiscalPeriod period, Guid actor,
        IReadOnlyList<FiscalClosingChecklistIssue> issues,
        CancellationToken cancellationToken)
    {
        var dueAt = DateTime.UtcNow.AddDays(3);
        foreach (var issue in issues)
        {
            var existing = await db.FiscalClosingChecklistItems
                .SingleOrDefaultAsync(x =>
                    x.FiscalPeriodId == period.Id &&
                    x.Module == issue.Module &&
                    x.ChecklistKey == issue.ChecklistKey &&
                    x.Status == FiscalClosingChecklistStatuses.Open,
                    cancellationToken);
            if (existing is not null)
            {
                existing.IssueCount = issue.IssueCount;
                existing.Details = issue.Details;
                existing.DueAt = dueAt;
                existing.Version++;
                continue;
            }

            var taskNumber = await taskNumbers.NextAsync("TASK", "TSK", 6);
            var task = new WorkTask
            {
                Number = taskNumber,
                Title = $"Closing {issue.Module} {period.Name}: {issue.Title}",
                Description = issue.Details,
                SourceType = TaskSourceTypes.System,
                Resource = PermissionResources.FiscalPeriod,
                EntityId = period.Id,
                Priority = TaskPriorities.High,
                StartAt = DateTime.UtcNow,
                DueAt = dueAt,
                CreatedBy = actor
            };
            db.WorkTasks.Add(task);
            db.TaskAssignees.Add(new TaskAssignee
            {
                TaskId = task.Id,
                UserId = actor,
                AssignedBy = actor
            });
            db.TaskChecklists.Add(new TaskChecklist
            {
                TaskId = task.Id,
                SortOrder = 1,
                Title = "Selesaikan issue closing dan ulangi proses close.",
                IsRequired = true,
                AssignedUserId = actor,
                DueAt = dueAt
            });
            db.FiscalClosingChecklistItems.Add(new FiscalClosingChecklistItem
            {
                FiscalPeriodId = period.Id,
                Module = issue.Module,
                ChecklistKey = issue.ChecklistKey,
                Title = issue.Title,
                IssueCount = issue.IssueCount,
                Details = issue.Details,
                TaskId = task.Id,
                DueAt = dueAt,
                CreatedBy = actor
            });
            await AddNotificationAsync(
                actor,
                "FISCAL_CLOSING_TASK",
                "Closing task baru",
                $"{task.Number} - {issue.Title}",
                NotificationSeverities.Warning,
                period.Id,
                $"fiscal-closing-task:{period.Id}:{issue.Module}:{issue.ChecklistKey}:{actor}",
                cancellationToken);
        }
    }

    private async Task UpdatePeriodStatusAsync(
        Guid periodId, Guid actor, string reason, CancellationToken cancellationToken)
    {
        var period = await db.FiscalPeriods.SingleAsync(x => x.Id == periodId, cancellationToken);
        var tracked = db.ChangeTracker.Entries<FiscalPeriodModuleLock>()
            .Where(x => x.Entity.FiscalPeriodId == periodId)
            .ToDictionary(x => x.Entity.Id, x => x.Entity.Status);
        var statuses = (await db.FiscalPeriodModuleLocks
                .Where(x => x.FiscalPeriodId == periodId)
                .Select(x => new { x.Id, x.Status })
                .ToListAsync(cancellationToken))
            .Select(x => tracked.GetValueOrDefault(x.Id, x.Status))
            .ToList();
        if (statuses.Count == 0)
            throw new InvalidOperationException("Fiscal Period wajib memiliki module lock.");
        var effective = statuses.OrderByDescending(FiscalPeriodStatuses.Rank).First();
        period.Status = effective;
        period.CloseNote = reason;
        period.UpdatedAt = DateTime.UtcNow;
        period.UpdatedBy = actor;
        period.Version++;
        if (effective == FiscalPeriodStatuses.SoftClosed)
        {
            period.SoftClosedAt ??= DateTime.UtcNow;
            period.SoftClosedBy ??= actor;
        }
        if (effective == FiscalPeriodStatuses.HardClosed)
        {
            period.HardClosedAt ??= DateTime.UtcNow;
            period.HardClosedBy ??= actor;
        }
    }

    internal static IReadOnlyList<PeriodRange> Generate(
        string type, DateOnly start, DateOnly end)
    {
        if (end < start)
            throw new InvalidOperationException("End Date tidak boleh sebelum Start Date.");
        return type switch
        {
            FiscalCalendarTypes.Monthly => GenerateMonthly(start, end),
            FiscalCalendarTypes.Period13 => GeneratePeriod13(start, end),
            FiscalCalendarTypes.FourFourFive => Generate445(start, end),
            FiscalCalendarTypes.Custom => [new(1, start, end)],
            _ => throw new InvalidOperationException("Calendar Type tidak valid.")
        };
    }

    private static IReadOnlyList<PeriodRange> GenerateMonthly(DateOnly start, DateOnly end)
    {
        var result = new List<PeriodRange>();
        var cursor = start;
        var number = 1;
        while (cursor <= end)
        {
            var proposed = cursor.AddMonths(1).AddDays(-1);
            if (proposed > end) proposed = end;
            result.Add(new(number++, cursor, proposed));
            cursor = proposed.AddDays(1);
        }
        return result;
    }

    private static IReadOnlyList<PeriodRange> GeneratePeriod13(DateOnly start, DateOnly end)
    {
        var result = new List<PeriodRange>();
        var cursor = start;
        for (var number = 1; number <= 13; number++)
        {
            var proposed = number == 13 ? end : cursor.AddDays(27);
            if (proposed > end) proposed = end;
            result.Add(new(number, cursor, proposed));
            cursor = proposed.AddDays(1);
            if (cursor > end)
            {
                if (number < 13)
                    result[^1] = result[^1] with { End = end };
                break;
            }
        }
        return result;
    }

    private static IReadOnlyList<PeriodRange> Generate445(DateOnly start, DateOnly end)
    {
        var result = new List<PeriodRange>();
        var cursor = start;
        for (var number = 1; number <= 12; number++)
        {
            var weeks = new[] { 4, 4, 5 }[(number - 1) % 3];
            var proposed = number == 12 ? end : cursor.AddDays(weeks * 7 - 1);
            if (proposed > end) proposed = end;
            result.Add(new(number, cursor, proposed));
            cursor = proposed.AddDays(1);
            if (cursor > end) break;
        }
        return result;
    }

    internal static string? ValidateCoverage(FiscalYear year, IReadOnlyList<FiscalPeriod> periods)
    {
        if (periods.Count == 0) return "Fiscal Year wajib memiliki period.";
        if (periods[0].StartDate != year.StartDate ||
            periods[^1].EndDate != year.EndDate)
            return "Period harus tepat menutup Fiscal Year.";
        for (var i = 0; i < periods.Count; i++)
        {
            if (periods[i].PeriodNo != i + 1 ||
                periods[i].EndDate < periods[i].StartDate)
                return "Nomor atau rentang period tidak valid.";
            if (i > 0 && periods[i].StartDate != periods[i - 1].EndDate.AddDays(1))
                return "Period tidak boleh memiliki gap atau overlap.";
        }
        return null;
    }

    private async Task<bool> OverlapsExistingPeriodAsync(
        Guid fiscalYearId, Guid? exceptPeriodId, DateOnly start, DateOnly end,
        CancellationToken cancellationToken) =>
        await db.FiscalPeriods.AnyAsync(x =>
            x.FiscalYearId == fiscalYearId &&
            x.Id != exceptPeriodId &&
            x.StartDate <= end &&
            start <= x.EndDate,
            cancellationToken);

    private async Task NotifyAdministratorsAsync(
        string eventCode, string title, string message, string severity,
        Guid periodId, string deduplicationKey, CancellationToken cancellationToken)
    {
        var administratorIds = await AdministratorUserIdsAsync(cancellationToken);
        foreach (var userId in administratorIds)
        {
            await AddNotificationAsync(
                userId, eventCode, title, message, severity, periodId,
                $"{deduplicationKey}:{userId}", cancellationToken);
        }
    }

    private async Task AddNotificationAsync(
        Guid recipientId, string eventCode, string title, string message,
        string severity, Guid periodId, string deduplicationKey,
        CancellationToken cancellationToken)
    {
        var active = await db.Users.AnyAsync(x =>
            x.Id == recipientId &&
            !x.IsDeleted &&
            x.Status == UserStatuses.Active,
            cancellationToken);
        if (!active) return;
        if (db.Notifications.Local.Any(x =>
                x.RecipientUserId == recipientId &&
                x.DeduplicationKey == deduplicationKey) ||
            await db.Notifications.AnyAsync(x =>
                x.RecipientUserId == recipientId &&
                x.DeduplicationKey == deduplicationKey,
                cancellationToken))
        {
            return;
        }
        db.Notifications.Add(new Notification
        {
            RecipientUserId = recipientId,
            EventCode = eventCode,
            Title = title,
            Message = message,
            Severity = severity,
            Resource = PermissionResources.FiscalPeriod,
            EntityId = periodId,
            DeepLink = $"/FiscalCalendar/Period?id={periodId}",
            DeduplicationKey = deduplicationKey
        });
    }

    private async Task<IReadOnlyList<Guid>> AdministratorUserIdsAsync(
        CancellationToken cancellationToken)
    {
        var roleIds = await db.Roles.AsNoTracking()
            .Where(x => x.NormalizedName == "ADMINISTRATOR" && !x.IsDeleted)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        var roleUserIds = await db.UserRoles.AsNoTracking()
            .Where(x => roleIds.Contains(x.RoleId))
            .Select(x => x.UserId)
            .ToListAsync(cancellationToken);
        var builtinIds = await db.Users.AsNoTracking()
            .Where(x => x.IsBuiltinAdmin && !x.IsDeleted &&
                        x.Status == UserStatuses.Active)
            .Select(x => x.Id)
            .ToListAsync(cancellationToken);
        return roleUserIds.Concat(builtinIds).Distinct().ToList();
    }

    private async Task<bool> IsAdministratorAsync(
        ClaimsPrincipal principal, CancellationToken cancellationToken)
    {
        if (principal.IsInRole("Administrator")) return true;
        var actor = Actor(principal);
        if (!actor.HasValue) return false;
        var administratorIds = await AdministratorUserIdsAsync(cancellationToken);
        return administratorIds.Contains(actor.Value);
    }

    private Task<bool> CanAsync(ClaimsPrincipal principal, string action) =>
        permissions.HasPermissionAsync(principal, PermissionResources.FiscalPeriod, action);

    private static Guid? Actor(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    private static string Required(string? value, string label, int maxLength)
    {
        var result = value?.Trim();
        if (string.IsNullOrWhiteSpace(result))
            throw new InvalidOperationException($"{label} wajib diisi.");
        if (result.Length > maxLength)
            throw new InvalidOperationException($"{label} maksimum {maxLength} karakter.");
        return result;
    }

    private static string? Optional(string? value, int length)
    {
        var result = value?.Trim();
        if (string.IsNullOrWhiteSpace(result)) return null;
        if (result.Length > length)
            throw new InvalidOperationException($"Nilai maksimum {length} karakter.");
        return result;
    }

    private static void ValidatePeriodDates(DateOnly start, DateOnly end)
    {
        if (end < start)
            throw new InvalidOperationException("End Date period tidak boleh sebelum Start Date.");
    }

    private static string PeriodCode(string yearCode, int periodNo) =>
        $"{yearCode}-P{periodNo:00}";

    private static MasterMutationResult Ok(Guid id, string code, long version) =>
        new(true, id, code, version, null);

    private static MasterMutationResult Fail(string error) =>
        new(false, null, null, null, error);

    private static MasterMutationResult Conflict(string label, long version) =>
        Fail($"{label} sudah berubah. Version saat ini {version}.");

    private static FiscalPostingCheckResult PostingFail(string error) =>
        new(false, null, null, null, false, error);

    internal sealed record PeriodRange(int Number, DateOnly Start, DateOnly End);
}
