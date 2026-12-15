using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SOPAPPLICATION.MasterData;
using SOPAPPLICATION.Security;
using SOPDB.MasterData;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPDB.Settings;
using SOPMODEL.Entities;
using SOPMODEL.Entities.MasterData;

namespace SOP.Tests;

public sealed class BankingServiceTests
{
    [Fact]
    public void Account_number_is_encrypted_authenticated_and_hashed_canonically()
    {
        var protector = Protector();
        var protectedNumber = protector.Protect("1234-5678 9012");

        Assert.DoesNotContain(
            "123456789012",
            Encoding.UTF8.GetString(
                protectedNumber.Ciphertext));
        Assert.Equal(
            protectedNumber.Hash,
            protector.Hash("123456789012"));
        Assert.Equal("9012", protectedNumber.Last4);
        Assert.Equal(
            "123456789012",
            protector.Unprotect(
                protectedNumber.Ciphertext,
                protectedNumber.Hash,
                protectedNumber.EncryptionKeyReference));

        protectedNumber.Ciphertext[^1] ^= 0x01;
        Assert.Throws<InvalidOperationException>(() =>
            protector.Unprotect(
                protectedNumber.Ciphertext,
                protectedNumber.Hash,
                protectedNumber.EncryptionKeyReference));
    }

    [Fact]
    public async Task Bank_requires_name_confirmation_and_merge_moves_accounts_atomically()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var first = await service.CreateBankAsync(
            principal,
            CreateBank("001", "Bank Sama", false));
        Assert.True(first.Succeeded, first.Error);

        var confirmationRequired = await service.CreateBankAsync(
            principal,
            CreateBank("002", "Bank Sama", false));
        Assert.False(confirmationRequired.Succeeded);
        Assert.Contains("konfirmasi", confirmationRequired.Error);
        var target = await service.CreateBankAsync(
            principal,
            CreateBank("002", "Bank Sama", true));
        Assert.True(target.Succeeded, target.Error);

        var account = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                data.Partner.Id,
                first.EntityId!.Value,
                data.Currency.Id,
                "100020003000"));
        Assert.True(
            account.Mutation.Succeeded,
            account.Mutation.Error);
        var source = await db.Banks.SingleAsync(
            x => x.Id == first.EntityId);
        var merged = await service.MergeBankAsync(
            principal,
            new MergeBankCommand(
                first.EntityId.Value,
                target.EntityId!.Value,
                source.Version));

        Assert.True(merged.Succeeded, merged.Error);
        Assert.Equal(
            target.EntityId,
            (await db.PartnerBankAccounts.SingleAsync()).BankId);
        Assert.True(source.IsDeleted);
        Assert.False(source.IsActive);
        Assert.Equal(target.EntityId, source.MergedIntoBankId);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Action == "MERGE");
    }

    [Fact]
    public async Task Duplicate_account_is_warning_not_block_and_unmask_is_audited()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var secondPartner = new BusinessPartner
        {
            Code = "BP0002",
            Name = "Second Partner",
            PartnerType = "Supplier"
        };
        db.BusinessPartners.Add(secondPartner);
        await db.SaveChangesAsync();
        var service = Service(db);
        var principal = Principal(data.User);
        var first = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                data.Partner.Id,
                data.Bank.Id,
                data.Currency.Id,
                "5555-6666-7777"));
        var duplicate = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                secondPartner.Id,
                data.Bank.Id,
                data.Currency.Id,
                "555566667777"));

        Assert.True(first.Mutation.Succeeded);
        Assert.True(duplicate.Mutation.Succeeded);
        Assert.Single(duplicate.DuplicateWarnings);
        Assert.EndsWith(
            "7777",
            duplicate.DuplicateWarnings[0].MaskedAccountNumber);

        var unmasked = await service.UnmaskPartnerBankAccountAsync(
            principal,
            first.Mutation.EntityId!.Value);
        Assert.True(unmasked.Succeeded, unmasked.Error);
        Assert.Equal("555566667777", unmasked.AccountNumber);
        Assert.Contains(
            await db.AuditLogs.ToListAsync(),
            x => x.Action == "UNMASK" &&
                 x.IsSensitive);
        Assert.DoesNotContain(
            await db.AuditLogs.ToListAsync(),
            x => (x.Summary ?? string.Empty).Contains(
                "555566667777",
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task Primary_mapping_is_unique_per_currency_direction_and_delete_clears_it()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var created = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                data.Partner.Id,
                data.Bank.Id,
                data.Currency.Id,
                "900010002000"));
        Assert.True(created.Mutation.Succeeded);
        var account = await db.PartnerBankAccounts.SingleAsync();

        var receipt = await service.SetPartnerBankAccountPrimaryAsync(
            principal,
            new SetPartnerBankAccountPrimaryCommand(
                account.Id,
                account.Version,
                BankAccountDirections.Receipt));
        Assert.True(receipt.Succeeded, receipt.Error);
        var payment = await service.SetPartnerBankAccountPrimaryAsync(
            principal,
            new SetPartnerBankAccountPrimaryCommand(
                account.Id,
                account.Version,
                BankAccountDirections.Payment));
        Assert.True(payment.Succeeded, payment.Error);
        Assert.Equal(
            2,
            await db.PartnerBankAccountPrimaries.CountAsync());

        var deleted = await service.SoftDeletePartnerBankAccountAsync(
            principal,
            account.Id,
            account.Version);
        Assert.True(deleted.Succeeded, deleted.Error);
        Assert.Empty(await db.PartnerBankAccountPrimaries.ToListAsync());
        Assert.True(account.IsDeleted);
        Assert.False(account.IsActive);
    }

    [Fact]
    public async Task Purpose_change_cannot_invalidate_existing_primary_mapping()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var created = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                data.Partner.Id,
                data.Bank.Id,
                data.Currency.Id,
                "910010002000"));
        Assert.True(created.Mutation.Succeeded);
        var account = await db.PartnerBankAccounts.SingleAsync();
        var primary = await service.SetPartnerBankAccountPrimaryAsync(
            principal,
            new SetPartnerBankAccountPrimaryCommand(
                account.Id,
                account.Version,
                BankAccountDirections.Receipt));
        Assert.True(primary.Succeeded, primary.Error);

        account.Purpose = BankAccountPurposes.Payment;
        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => db.SaveChangesAsync());

        Assert.Contains("Primary mapping", exception.Message);
    }

    [Fact]
    public async Task Changing_number_resets_verification_and_never_audits_plaintext()
    {
        await using var db = CreateDatabase();
        var data = await SeedBaseAsync(db);
        var service = Service(db);
        var principal = Principal(data.User);
        var created = await service.CreatePartnerBankAccountAsync(
            principal,
            CreateAccount(
                data.Partner.Id,
                data.Bank.Id,
                data.Currency.Id,
                "700010002000"));
        var account = await db.PartnerBankAccounts.SingleAsync();
        var verified = await service.VerifyPartnerBankAccountAsync(
            principal,
            new VerifyPartnerBankAccountCommand(
                account.Id,
                account.Version,
                BankAccountVerificationStatuses.Verified));
        Assert.True(verified.Succeeded, verified.Error);

        var replaced =
            await service.ReplacePartnerBankAccountNumberAsync(
                principal,
                new ReplacePartnerBankAccountNumberCommand(
                    account.Id,
                    account.Version,
                    "811122223333"));
        Assert.True(
            replaced.Mutation.Succeeded,
            replaced.Mutation.Error);
        Assert.Equal(
            BankAccountVerificationStatuses.Unverified,
            account.VerificationStatus);
        Assert.Null(account.VerifiedAt);
        Assert.Null(account.VerifiedBy);
        Assert.Equal("3333", account.AccountNumberLast4);
        Assert.DoesNotContain(
            await db.AuditLogs.ToListAsync(),
            x => (x.BeforeJson ?? string.Empty).Contains("811122223333") ||
                 (x.AfterJson ?? string.Empty).Contains("811122223333") ||
                 (x.Summary ?? string.Empty).Contains("811122223333"));
    }

    private static BankingService Service(
        ApplicationDbContext db) =>
        new(
            db,
            new AllowAllPermissionChecker(),
            new UnmaskedFieldAccessService(),
            new MasterCodeService(db),
            new AuditService(db),
            Protector());

    private static PartnerBankAccountProtector Protector() =>
        new(Options.Create(new SecretSettingOptions
        {
            MasterKeyBase64 = Convert.ToBase64String(
                Enumerable.Range(1, 32)
                    .Select(x => (byte)x)
                    .ToArray()),
            KeyReference = "test:v1"
        }));

    private static ApplicationDbContext CreateDatabase()
    {
        var options =
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
                .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<SeedData> SeedBaseAsync(
        ApplicationDbContext db)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = "banking-tester",
            NormalizedUserName = "BANKING-TESTER",
            Email = "banking@example.test",
            NormalizedEmail = "BANKING@EXAMPLE.TEST",
            EmailCanonical = "banking@example.test",
            FullName = "Banking Tester",
            Status = UserStatuses.Active
        };
        var partner = new BusinessPartner
        {
            Code = "BP0001",
            Name = "Test Partner",
            PartnerType = "Both"
        };
        var currency = new Currency
        {
            Code = "CUR0001",
            CurrencyCode = "IDR",
            IsoCode = "IDR",
            IsoNumericCode = "360",
            Name = "Rupiah",
            Symbol = "Rp",
            IsActive = true
        };
        var bank = new Bank
        {
            Code = "BNK0000",
            BankCode = "000",
            Name = "Seed Bank",
            BankType = BankTypes.Commercial,
            CountryCode = "ID",
            IsActive = true,
            CreatedBy = user.Id,
            UpdatedBy = user.Id
        };
        db.AddRange(user, partner, currency, bank);
        await db.SaveChangesAsync();
        return new SeedData(user, partner, currency, bank);
    }

    private static CreateBankCommand CreateBank(
        string bankCode,
        string name,
        bool confirmSimilarName) =>
        new(
            null,
            bankCode,
            name,
            name,
            BankTypes.Commercial,
            "ID",
            null,
            null,
            null,
            confirmSimilarName);

    private static CreatePartnerBankAccountCommand CreateAccount(
        Guid partnerId,
        Guid bankId,
        Guid currencyId,
        string accountNumber) =>
        new(
            partnerId,
            null,
            bankId,
            "Main",
            accountNumber,
            "Test Holder",
            currencyId,
            null,
            BankAccountPurposes.Both,
            null);

    private static ClaimsPrincipal Principal(ApplicationUser user) =>
        new(new ClaimsIdentity(
        [
            new Claim(
                ClaimTypes.NameIdentifier,
                user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName!)
        ], "Test"));

    private sealed record SeedData(
        ApplicationUser User,
        BusinessPartner Partner,
        Currency Currency,
        Bank Bank);

    private sealed class AllowAllPermissionChecker :
        IPermissionChecker
    {
        public Task<bool> HasPermissionAsync(
            ClaimsPrincipal principal,
            string resource,
            string action) => Task.FromResult(true);
    }

    private sealed class UnmaskedFieldAccessService :
        IFieldAccessService
    {
        public Task<FieldAccessPolicy> GetPolicyAsync(
            ClaimsPrincipal principal,
            string resource,
            bool auditUnmasked = false,
            string? contextEntityId = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new FieldAccessPolicy(
                new Dictionary<string, FieldAccessRule>
                {
                    ["accountNumber"] = new(
                        "accountNumber",
                        true,
                        1,
                        true,
                        1,
                        false,
                        true,
                        true)
                }));

        public Task<bool> CanEditAsync(
            ClaimsPrincipal principal,
            string resource,
            string fieldKey,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }
}
