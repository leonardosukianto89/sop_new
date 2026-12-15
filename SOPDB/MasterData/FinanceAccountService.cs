using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed class FinanceAccountService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    AuditService audit) : IFinanceAccountService
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    public async Task<MasterMutationResult> CreateDraftAsync(
        ClaimsPrincipal principal,
        CreateFinanceAccountDraftCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Chart of Accounts.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }

        FinanceAccountDraftData data;
        try
        {
            data = Normalize(new FinanceAccountDraftData(
                command.ReferenceCode,
                command.AccountNumber,
                command.Name,
                command.ParentAccountId,
                command.AccountTypeId,
                command.AccountSubtypeId,
                command.IsPostable,
                command.IsControlAccount,
                command.AllowManualJournal,
                command.RequiresReconciliation,
                command.CurrencyId,
                command.SystemAccountKey,
                FinanceAccountStatuses.Active,
                command.InternalNote));
            await ValidateAsync(null, data, cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        var type = await db.FinanceAccountTypes.AsNoTracking()
            .SingleAsync(x => x.Id == data.AccountTypeId, cancellationToken);
        var now = DateTime.UtcNow;
        var account = new FinanceAccount
        {
            Code = await codeService.NextCodeAsync(
                PermissionResources.FinanceAccount,
                "ACC",
                5),
            Status = FinanceAccountStatuses.Draft,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        Apply(account, data, type.NormalBalance, preserveDraftStatus: true);
        db.FinanceAccounts.Add(account);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return Failure("Account Number, Reference Code, atau relasi COA tidak valid.");
        }
        await audit.WriteAsync(
            principal,
            "CREATE_DRAFT",
            PermissionResources.FinanceAccount,
            account.Id.ToString(),
            $"membuat draft account {account.Code}.",
            after: Snapshot(account),
            cancellationToken: cancellationToken);
        return Success(account.Id, account.Code, account.Version);
    }

    public async Task<MasterMutationResult> CreateSubtypeAsync(
        ClaimsPrincipal principal,
        CreateFinanceAccountSubtypeCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return Failure("Tidak memiliki akses membuat Account Subtype.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        string code;
        string name;
        string behavior;
        try
        {
            code = Required(command.Code, "Kode Subtype", 30)
                .ToUpperInvariant();
            name = Required(command.Name, "Nama Subtype", 100);
            behavior = Required(
                command.SystemBehaviorKey,
                "System Behavior Key",
                50).ToUpperInvariant();
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }
        if (!await db.FinanceAccountTypes.AsNoTracking().AnyAsync(
                x => x.Id == command.AccountTypeId && x.IsActive,
                cancellationToken))
        {
            return Failure("Account Type aktif wajib dipilih.");
        }
        if (await db.FinanceAccountSubtypes.AsNoTracking().AnyAsync(
                x => x.Code == code ||
                     x.SystemBehaviorKey == behavior,
                cancellationToken))
        {
            return Failure("Kode atau System Behavior Key subtype sudah digunakan.");
        }
        var now = DateTime.UtcNow;
        var subtype = new FinanceAccountSubtype
        {
            Code = code,
            Name = name,
            AccountTypeId = command.AccountTypeId,
            SystemBehaviorKey = behavior,
            IsSystem = false,
            IsActive = true,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.FinanceAccountSubtypes.Add(subtype);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "CREATE_SUBTYPE",
            PermissionResources.FinanceAccount,
            subtype.Id.ToString(),
            $"membuat Account Subtype {subtype.Code}.",
            after: new
            {
                subtype.Id,
                subtype.Code,
                subtype.Name,
                subtype.AccountTypeId,
                subtype.SystemBehaviorKey,
                subtype.IsActive
            },
            cancellationToken: cancellationToken);
        return Success(subtype.Id, subtype.Code, subtype.Version);
    }

    public async Task<MasterMutationResult> StartRevisionAsync(
        ClaimsPrincipal principal,
        StartFinanceAccountRevisionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
        {
            return Failure("Tidak memiliki akses merevisi Chart of Accounts.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(
            x => x.Id == command.FinanceAccountId && !x.IsDeleted,
            cancellationToken);
        if (account is null)
        {
            return Failure("Account tidak ditemukan.");
        }
        if (account.Version != command.ExpectedVersion)
        {
            return Failure($"Account sudah berubah. Version saat ini {account.Version}.");
        }
        if (account.Status == FinanceAccountStatuses.Draft)
        {
            return Failure("Draft awal dapat langsung diedit dan diajukan approval.");
        }
        if (await HasOpenRequestAsync(account.Id, cancellationToken))
        {
            return Failure("Masih ada revision Draft/Pending untuk account ini.");
        }

        var request = new FinanceAccountChangeRequest
        {
            FinanceAccountId = account.Id,
            RevisionNo = await NextRevisionNoAsync(account.Id, cancellationToken),
            ChangeType = FinanceAccountChangeTypes.Update,
            Status = FinanceAccountApprovalStatuses.Draft,
            ProposedDataJson = Serialize(SnapshotData(account)),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = actorId.Value
        };
        db.FinanceAccountChangeRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "START_REVISION",
            PermissionResources.FinanceAccount,
            account.Id.ToString(),
            $"memulai revision {request.RevisionNo} untuk account {account.Code}.",
            after: Snapshot(request),
            cancellationToken: cancellationToken);
        return Success(request.Id, account.Code, request.Version);
    }

    public async Task<MasterMutationResult> SubmitAsync(
        ClaimsPrincipal principal,
        SubmitFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Submit))
        {
            return Failure("Tidak memiliki akses mengajukan approval Chart of Accounts.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(
            x => x.Id == command.FinanceAccountId && !x.IsDeleted,
            cancellationToken);
        if (account is null)
        {
            return Failure("Account tidak ditemukan.");
        }

        FinanceAccountChangeRequest request;
        FinanceAccountDraftData data;
        if (command.ChangeRequestId.HasValue)
        {
            var existingRequest = await db.FinanceAccountChangeRequests.SingleOrDefaultAsync(
                x => x.Id == command.ChangeRequestId.Value &&
                     x.FinanceAccountId == account.Id,
                cancellationToken);
            if (existingRequest is null)
            {
                return Failure("Revision account tidak ditemukan.");
            }
            request = existingRequest;
            if (request.Version != command.ExpectedVersion)
            {
                return Failure($"Revision sudah berubah. Version saat ini {request.Version}.");
            }
            if (request.Status != FinanceAccountApprovalStatuses.Draft)
            {
                return Failure("Hanya revision Draft yang dapat diajukan.");
            }
            data = Deserialize(request.ProposedDataJson);
        }
        else
        {
            if (account.Version != command.ExpectedVersion)
            {
                return Failure($"Account sudah berubah. Version saat ini {account.Version}.");
            }
            if (account.Status != FinanceAccountStatuses.Draft)
            {
                return Failure("Account aktif harus direvisi melalui revision draft.");
            }
            if (await HasOpenRequestAsync(account.Id, cancellationToken))
            {
                return Failure("Masih ada approval terbuka untuk account ini.");
            }
            data = SnapshotData(account) with
            {
                Status = FinanceAccountStatuses.Active
            };
            request = new FinanceAccountChangeRequest
            {
                FinanceAccountId = account.Id,
                RevisionNo = await NextRevisionNoAsync(account.Id, cancellationToken),
                ChangeType = FinanceAccountChangeTypes.Create,
                Status = FinanceAccountApprovalStatuses.Draft,
                ProposedDataJson = Serialize(data),
                CreatedAt = DateTime.UtcNow,
                CreatedBy = actorId.Value,
                UpdatedAt = DateTime.UtcNow,
                UpdatedBy = actorId.Value
            };
            db.FinanceAccountChangeRequests.Add(request);
        }

        try
        {
            data = Normalize(data);
            await ValidateAsync(account, data, cancellationToken);
            ValidatePostedLock(account, data);
        }
        catch (InvalidOperationException exception)
        {
            return Failure(exception.Message);
        }

        request.ProposedDataJson = Serialize(data);
        request.Status = FinanceAccountApprovalStatuses.Pending;
        request.SubmittedAt = DateTime.UtcNow;
        request.SubmittedBy = actorId.Value;
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = actorId.Value;
        request.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "SUBMIT",
            PermissionResources.FinanceAccount,
            account.Id.ToString(),
            $"mengajukan revision {request.RevisionNo} account {account.Code}.",
            after: Snapshot(request),
            cancellationToken: cancellationToken);
        return Success(request.Id, account.Code, request.Version);
    }

    public Task<MasterMutationResult> ApproveAsync(
        ClaimsPrincipal principal,
        DecideFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default) =>
        DecideAsync(principal, command, approve: true, cancellationToken);

    public Task<MasterMutationResult> RejectAsync(
        ClaimsPrincipal principal,
        DecideFinanceAccountChangeCommand command,
        CancellationToken cancellationToken = default) =>
        DecideAsync(principal, command, approve: false, cancellationToken);

    public async Task<MasterMutationResult> RequestDeleteAsync(
        ClaimsPrincipal principal,
        StartFinanceAccountRevisionCommand command,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Delete))
        {
            return Failure("Tidak memiliki akses menghapus Chart of Accounts.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var account = await db.FinanceAccounts.SingleOrDefaultAsync(
            x => x.Id == command.FinanceAccountId && !x.IsDeleted,
            cancellationToken);
        if (account is null)
        {
            return Failure("Account tidak ditemukan.");
        }
        if (account.Version != command.ExpectedVersion)
        {
            return Failure($"Account sudah berubah. Version saat ini {account.Version}.");
        }
        if (account.HasPostedActivity)
        {
            return Failure("Account yang pernah diposting tidak dapat dihapus.");
        }
        if (await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.ParentAccountId == account.Id && !x.IsDeleted,
                cancellationToken))
        {
            return Failure("Account yang masih memiliki child tidak dapat dihapus.");
        }
        if (await HasOpenRequestAsync(account.Id, cancellationToken))
        {
            return Failure("Masih ada revision Draft/Pending untuk account ini.");
        }

        var request = new FinanceAccountChangeRequest
        {
            FinanceAccountId = account.Id,
            RevisionNo = await NextRevisionNoAsync(account.Id, cancellationToken),
            ChangeType = FinanceAccountChangeTypes.Delete,
            Status = FinanceAccountApprovalStatuses.Pending,
            ProposedDataJson = Serialize(SnapshotData(account)),
            CreatedAt = DateTime.UtcNow,
            CreatedBy = actorId.Value,
            UpdatedAt = DateTime.UtcNow,
            UpdatedBy = actorId.Value,
            SubmittedAt = DateTime.UtcNow,
            SubmittedBy = actorId.Value
        };
        db.FinanceAccountChangeRequests.Add(request);
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            "REQUEST_DELETE",
            PermissionResources.FinanceAccount,
            account.Id.ToString(),
            $"mengajukan delete account unused {account.Code}.",
            after: Snapshot(request),
            cancellationToken: cancellationToken);
        return Success(request.Id, account.Code, request.Version);
    }

    private async Task<MasterMutationResult> DecideAsync(
        ClaimsPrincipal principal,
        DecideFinanceAccountChangeCommand command,
        bool approve,
        CancellationToken cancellationToken)
    {
        var action = approve
            ? PermissionActions.Approve
            : PermissionActions.Reject;
        if (!await CanAsync(principal, action))
        {
            return Failure($"Tidak memiliki akses {action} Chart of Accounts.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return Failure("Identitas actor tidak valid.");
        }
        var request = await db.FinanceAccountChangeRequests.SingleOrDefaultAsync(
            x => x.Id == command.ChangeRequestId,
            cancellationToken);
        if (request is null)
        {
            return Failure("Approval request tidak ditemukan.");
        }
        if (request.Version != command.ExpectedVersion)
        {
            return Failure($"Approval sudah berubah. Version saat ini {request.Version}.");
        }
        if (request.Status != FinanceAccountApprovalStatuses.Pending)
        {
            return Failure("Hanya approval Pending yang dapat diputuskan.");
        }
        var account = await db.FinanceAccounts.SingleAsync(
            x => x.Id == request.FinanceAccountId && !x.IsDeleted,
            cancellationToken);
        var before = Snapshot(account);

        if (approve)
        {
            if (request.ChangeType == FinanceAccountChangeTypes.Delete)
            {
                if (account.HasPostedActivity ||
                    await db.FinanceAccounts.AsNoTracking().AnyAsync(
                        x => x.ParentAccountId == account.Id && !x.IsDeleted,
                        cancellationToken))
                {
                    return Failure("Delete ditolak karena account sudah digunakan atau memiliki child.");
                }
                account.IsDeleted = true;
                account.DeletedAt = DateTime.UtcNow;
                account.DeletedBy = actorId.Value;
            }
            else
            {
                FinanceAccountDraftData data;
                FinanceAccountType type;
                try
                {
                    data = Normalize(Deserialize(request.ProposedDataJson));
                    type = await ValidateAsync(account, data, cancellationToken);
                    ValidatePostedLock(account, data);
                }
                catch (InvalidOperationException exception)
                {
                    return Failure(exception.Message);
                }
                Apply(account, data, type.NormalBalance);
            }
            account.UpdatedAt = DateTime.UtcNow;
            account.UpdatedBy = actorId.Value;
            account.Version++;
            request.Status = FinanceAccountApprovalStatuses.Approved;
        }
        else
        {
            request.Status = FinanceAccountApprovalStatuses.Rejected;
        }

        request.DecisionNote = Optional(command.DecisionNote, 1000);
        request.DecidedAt = DateTime.UtcNow;
        request.DecidedBy = actorId.Value;
        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = actorId.Value;
        request.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(
            principal,
            approve ? "APPROVE" : "REJECT",
            PermissionResources.FinanceAccount,
            account.Id.ToString(),
            $"{(approve ? "menyetujui" : "menolak")} revision {request.RevisionNo} account {account.Code}.",
            before,
            new { Account = Snapshot(account), Request = Snapshot(request) },
            cancellationToken: cancellationToken);
        return Success(account.Id, account.Code, account.Version);
    }

    private async Task<FinanceAccountType> ValidateAsync(
        FinanceAccount? account,
        FinanceAccountDraftData data,
        CancellationToken cancellationToken)
    {
        var accountId = account?.Id ?? Guid.Empty;
        var type = await db.FinanceAccountTypes.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == data.AccountTypeId && x.IsActive,
                cancellationToken) ??
            throw new InvalidOperationException("Account Type aktif wajib dipilih.");
        var subtype = await db.FinanceAccountSubtypes.AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == data.AccountSubtypeId && x.IsActive,
                cancellationToken) ??
            throw new InvalidOperationException("Account Subtype aktif wajib dipilih.");
        if (subtype.AccountTypeId != type.Id)
        {
            throw new InvalidOperationException("Account Subtype harus sesuai Account Type.");
        }
        if (data.IsControlAccount && data.AllowManualJournal)
        {
            throw new InvalidOperationException("Control account wajib menolak manual journal.");
        }
        if (!FinanceAccountStatuses.All.Contains(data.Status) ||
            data.Status == FinanceAccountStatuses.Draft)
        {
            throw new InvalidOperationException("Target status harus Active atau Inactive.");
        }
        if (data.CurrencyId.HasValue &&
            !await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == data.CurrencyId && x.IsActive && !x.IsDeleted,
                cancellationToken))
        {
            throw new InvalidOperationException("Fixed Currency harus memilih Currency aktif.");
        }
        if (await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.Id != accountId &&
                     !x.IsDeleted &&
                     x.AccountNumber == data.AccountNumber,
                cancellationToken))
        {
            throw new InvalidOperationException("Account Number sudah digunakan.");
        }
        if (data.ReferenceCode is not null &&
            await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.Id != accountId &&
                     !x.IsDeleted &&
                     x.ReferenceCode == data.ReferenceCode,
                cancellationToken))
        {
            throw new InvalidOperationException("Reference Code account sudah digunakan.");
        }
        if (data.SystemAccountKey is not null &&
            await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.Id != accountId &&
                     !x.IsDeleted &&
                     x.SystemAccountKey == data.SystemAccountKey,
                cancellationToken))
        {
            throw new InvalidOperationException("System Account Key sudah digunakan.");
        }
        if (data.ParentAccountId.HasValue)
        {
            if (account is not null && data.ParentAccountId == account.Id)
            {
                throw new InvalidOperationException("Account tidak dapat menjadi parent dirinya sendiri.");
            }
            var parent = await db.FinanceAccounts.AsNoTracking()
                .SingleOrDefaultAsync(
                    x => x.Id == data.ParentAccountId &&
                         !x.IsDeleted &&
                         x.Status == FinanceAccountStatuses.Active,
                    cancellationToken) ??
                throw new InvalidOperationException("Parent Account aktif wajib dipilih.");
            if (parent.IsPostable)
            {
                throw new InvalidOperationException("Posting account tidak dapat menjadi parent.");
            }
            if (account is not null &&
                await CreatesCycleAsync(account.Id, parent.Id, cancellationToken))
            {
                throw new InvalidOperationException("Hierarchy account tidak boleh membentuk cycle.");
            }
        }
        if (data.IsPostable && account is not null &&
            await db.FinanceAccounts.AsNoTracking().AnyAsync(
                x => x.ParentAccountId == account.Id &&
                     !x.IsDeleted &&
                     x.Status == FinanceAccountStatuses.Active,
                cancellationToken))
        {
            throw new InvalidOperationException("Account dengan child aktif tidak dapat menjadi postable.");
        }
        return type;
    }

    private async Task<bool> CreatesCycleAsync(
        Guid accountId,
        Guid parentId,
        CancellationToken cancellationToken)
    {
        var visited = new HashSet<Guid>();
        var current = (Guid?)parentId;
        while (current.HasValue && visited.Add(current.Value))
        {
            if (current.Value == accountId)
            {
                return true;
            }
            current = await db.FinanceAccounts.AsNoTracking()
                .Where(x => x.Id == current.Value && !x.IsDeleted)
                .Select(x => x.ParentAccountId)
                .SingleOrDefaultAsync(cancellationToken);
        }
        return false;
    }

    private static void ValidatePostedLock(
        FinanceAccount account,
        FinanceAccountDraftData data)
    {
        if (!account.HasPostedActivity)
        {
            return;
        }
        if (account.AccountNumber != data.AccountNumber ||
            account.AccountTypeId != data.AccountTypeId ||
            account.AccountSubtypeId != data.AccountSubtypeId ||
            account.CurrencyId != data.CurrencyId ||
            account.IsPostable != data.IsPostable ||
            account.IsControlAccount != data.IsControlAccount ||
            account.SystemAccountKey != data.SystemAccountKey)
        {
            throw new InvalidOperationException(
                "Account yang pernah diposting mengunci number, type, subtype, currency, postable, control, dan system key.");
        }
    }

    private static FinanceAccountDraftData Normalize(FinanceAccountDraftData data)
    {
        var isControl = data.IsControlAccount;
        return data with
        {
            ReferenceCode = Optional(data.ReferenceCode, 100),
            AccountNumber = Required(data.AccountNumber, "Account Number", 50)
                .ToUpperInvariant(),
            Name = Required(data.Name, "Nama Account", 200),
            AllowManualJournal = !isControl && data.AllowManualJournal,
            SystemAccountKey = Optional(data.SystemAccountKey, 50)
                ?.ToUpperInvariant(),
            Status = Required(data.Status, "Status", 20),
            InternalNote = Optional(data.InternalNote, 2000)
        };
    }

    private static FinanceAccountDraftData SnapshotData(FinanceAccount account) =>
        new(
            account.ReferenceCode,
            account.AccountNumber,
            account.Name,
            account.ParentAccountId,
            account.AccountTypeId,
            account.AccountSubtypeId,
            account.IsPostable,
            account.IsControlAccount,
            account.AllowManualJournal,
            account.RequiresReconciliation,
            account.CurrencyId,
            account.SystemAccountKey,
            account.Status,
            account.InternalNote);

    private static void Apply(
        FinanceAccount account,
        FinanceAccountDraftData data,
        string normalBalance,
        bool preserveDraftStatus = false)
    {
        account.ReferenceCode = data.ReferenceCode;
        account.AccountNumber = data.AccountNumber;
        account.Name = data.Name;
        account.ParentAccountId = data.ParentAccountId;
        account.AccountTypeId = data.AccountTypeId;
        account.AccountSubtypeId = data.AccountSubtypeId;
        account.NormalBalance = normalBalance;
        account.IsPostable = data.IsPostable;
        account.IsControlAccount = data.IsControlAccount;
        account.AllowManualJournal = data.AllowManualJournal;
        account.RequiresReconciliation = data.RequiresReconciliation;
        account.CurrencyId = data.CurrencyId;
        account.SystemAccountKey = data.SystemAccountKey;
        if (!preserveDraftStatus)
        {
            account.Status = data.Status;
        }
        account.InternalNote = data.InternalNote;
    }

    public static string Serialize(FinanceAccountDraftData data) =>
        JsonSerializer.Serialize(data, JsonOptions);

    public static FinanceAccountDraftData Deserialize(string json) =>
        JsonSerializer.Deserialize<FinanceAccountDraftData>(json, JsonOptions) ??
        throw new InvalidOperationException("Payload revision account tidak valid.");

    private Task<bool> HasOpenRequestAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        db.FinanceAccountChangeRequests.AsNoTracking().AnyAsync(
            x => x.FinanceAccountId == accountId &&
                 (x.Status == FinanceAccountApprovalStatuses.Draft ||
                  x.Status == FinanceAccountApprovalStatuses.Pending),
            cancellationToken);

    private async Task<int> NextRevisionNoAsync(
        Guid accountId,
        CancellationToken cancellationToken) =>
        (await db.FinanceAccountChangeRequests
            .Where(x => x.FinanceAccountId == accountId)
            .MaxAsync(x => (int?)x.RevisionNo, cancellationToken) ?? 0) + 1;

    private Task<bool> CanAsync(ClaimsPrincipal principal, string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.FinanceAccount,
            action);

    private static Guid? ActorId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actorId)
            ? actorId
            : null;

    private static string Required(
        string? value,
        string label,
        int maximumLength)
    {
        var normalized = value?.Trim() ?? string.Empty;
        if (normalized.Length == 0)
        {
            throw new InvalidOperationException($"{label} wajib diisi.");
        }
        if (normalized.Length > maximumLength)
        {
            throw new InvalidOperationException(
                $"{label} maksimum {maximumLength} karakter.");
        }
        return normalized;
    }

    private static string? Optional(string? value, int maximumLength)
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

    private static object Snapshot(FinanceAccount account) => new
    {
        account.Id,
        account.Code,
        account.ReferenceCode,
        LedgerNumber = account.AccountNumber,
        account.Name,
        account.ParentAccountId,
        account.AccountTypeId,
        account.AccountSubtypeId,
        account.NormalBalance,
        account.IsPostable,
        account.IsControlAccount,
        account.AllowManualJournal,
        account.RequiresReconciliation,
        account.CurrencyId,
        account.SystemAccountKey,
        account.Status,
        account.HasPostedActivity,
        account.IsDeleted,
        account.Version
    };

    private static object Snapshot(FinanceAccountChangeRequest request) => new
    {
        request.Id,
        request.FinanceAccountId,
        request.RevisionNo,
        request.ChangeType,
        request.Status,
        request.SubmittedAt,
        request.SubmittedBy,
        request.DecidedAt,
        request.DecidedBy,
        request.DecisionNote,
        request.Version
    };

    private static MasterMutationResult Success(
        Guid id,
        string code,
        long version) =>
        new(true, id, code, version, null);

    private static MasterMutationResult Failure(string error) =>
        new(false, null, null, null, error);
}
