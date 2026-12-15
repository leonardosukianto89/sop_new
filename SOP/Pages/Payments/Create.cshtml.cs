using SOP.Services;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.Payments;

public sealed class CreateModel(
    ApplicationDbContext db,
    IPaymentService paymentService,
    IPermissionChecker permissionChecker) : PageModel
{
    [BindProperty] public PaymentInput Input { get; set; } = new();
    public IReadOnlyList<Option> Branches { get; private set; } = [];
    public IReadOnlyList<Option> Partners { get; private set; } = [];
    public IReadOnlyList<Option> Currencies { get; private set; } = [];
    public IReadOnlyList<Option> Methods { get; private set; } = [];
    public IReadOnlyList<Option> CashBankAccounts { get; private set; } = [];
    public IReadOnlyList<Option> PartnerBankAccounts { get; private set; } = [];
    public IReadOnlyList<string> Directions { get; } = PaymentDirections.All;

    public async Task<IActionResult> OnGetAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        var defaults = await db.ReadTransactionDefaultsAsync(User, HttpContext.RequestAborted);
        if (Input.BranchId == Guid.Empty) Input.BranchId = defaults?.BranchId ?? Guid.Empty;
        if (Input.CurrencyId == Guid.Empty) Input.CurrencyId = defaults?.CurrencyId ?? Guid.Empty;
        await LoadAsync();
        Input.TransactionDate = DateOnly.FromDateTime(defaults is null ? DateTime.UtcNow :
            SOPDB.Services.BusinessDateClock.ToCompanyLocal(DateTime.UtcNow, defaults.Timezone));
        Input.ValueDate = Input.TransactionDate;
        Input.ExchangeRateSnapshot = 1m;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!await CanCreateAsync()) return Forbid();
        await LoadAsync();
        if (!ModelState.IsValid) return Page();
        var result = await paymentService.CreateAsync(
            new CreatePaymentCommand(
                Input.Direction,
                Input.BranchId,
                Input.BusinessPartnerId,
                Input.CurrencyId,
                Input.PaymentMethodId,
                Input.CashBankAccountId,
                Input.PartnerBankAccountId,
                Input.TransactionDate,
                Input.ValueDate,
                Input.Amount,
                Input.ExchangeRateSnapshot,
                Input.ReferenceNumber,
                Input.Note,
                Input.IdempotencyKey, BalanceSide: Input.BalanceSide),
            User);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors ?? [])
            {
                ModelState.AddModelError(string.Empty, error);
            }
            return Page();
        }

        TempData["Success"] = $"Payment {result.Number} berhasil dibuat. Tambahkan allocation dari tab Allocation.";
        return await this.ToTransactionAsync<SOPMODEL.Entities.Finance.Payment>(db, result.Id, "/Payments/Overview", "/Payments/Index", new { id = result.Id, type = "payment" }, new { type = "payment" });
    }

    private Task<bool> CanCreateAsync()
        => permissionChecker.HasPermissionAsync(
            User,
            PermissionResources.Payment,
            PermissionActions.Create);

    private async Task LoadAsync()
    {
        using var entry = db.BeginTransactionEntry();
        Branches = await db.Branches.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Partners = await db.BusinessPartners.AsNoTracking()
            .Where(x => x.IsActive)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        Currencies = await db.Currencies.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.CurrencyCode)
            .Select(x => new Option(x.Id, x.CurrencyCode, x.Name))
            .ToListAsync();
        Methods = await db.PaymentMethods.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new Option(x.Id, x.Code, x.Name))
            .ToListAsync();
        CashBankAccounts = await SOPDB.Finance.CashBankAccountPolicy.Eligible(db, Input.CurrencyId == Guid.Empty ? null : Input.CurrencyId)
            .OrderBy(x => x.AccountNumber)
            .Select(x => new Option(x.Id, x.AccountNumber, x.Name))
            .ToListAsync();
        PartnerBankAccounts = await db.PartnerBankAccounts.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted)
            .OrderBy(x => x.Code)
            .Select(x => new Option(
                x.Id,
                x.Code,
                x.AccountHolderName + " \u00B7 " + x.AccountNumberLast4))
            .ToListAsync();
    }

    public sealed class PaymentInput
    {
        public string IdempotencyKey { get; set; } = Guid.NewGuid().ToString("N");
        [Required, MaxLength(30)] public string Direction { get; set; } = PaymentDirections.Inbound;
        [MaxLength(10)] public string? BalanceSide { get; set; }
        public Guid BranchId { get; set; }
        public Guid? BusinessPartnerId { get; set; }
        public Guid CurrencyId { get; set; }
        public Guid PaymentMethodId { get; set; }
        public Guid? CashBankAccountId { get; set; }
        public Guid? PartnerBankAccountId { get; set; }
        public DateOnly TransactionDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        public DateOnly ValueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        [Range(typeof(decimal), "0.01", "999999999999999")]
        public decimal Amount { get; set; }
        [Range(typeof(decimal), "0.000000000001", "999999999999999")]
        public decimal ExchangeRateSnapshot { get; set; } = 1m;
        [MaxLength(70)] public string? ReferenceNumber { get; set; }
        [MaxLength(1000)] public string? Note { get; set; }
    }

    public sealed record Option(Guid Id, string Code, string Name);
}
