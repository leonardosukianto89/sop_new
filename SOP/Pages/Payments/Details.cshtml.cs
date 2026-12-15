using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPMODEL.Entities.Finance;

namespace SOP.Pages.Payments;

[Authorize]
public sealed class DetailsModel(ApplicationDbContext db, IPaymentOperationsService service, IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PaymentId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? AllocationId { get; set; }
    [BindProperty] public long Version { get; set; }
    [BindProperty] public AllocationInput Input { get; set; } = new();
    [BindProperty] public InstrumentInput Instrument { get; set; } = new();
    public Payment Payment { get; private set; } = null!;
    public bool CanEdit { get; private set; }
    public IReadOnlyList<Line> Lines { get; private set; } = [];
    public IReadOnlyList<PaymentInstrument> Instruments { get; private set; } = [];
    public IReadOnlyList<BankOption> Banks { get; private set; } = [];
    public async Task<IActionResult> OnGetAsync()
    {
        if (!await LoadAsync()) return NotFound();
        if (AllocationId.HasValue)
        {
            var line = await db.PaymentAllocations.AsNoTracking().SingleOrDefaultAsync(x => x.Id == AllocationId && x.PaymentId == PaymentId);
            if (line is null) return NotFound();
            Input = new() { Amount = line.Amount, FeeAmount = line.FeeAmount, DiscountAmount = line.DiscountAmount, WriteOffAmount = line.WriteOffAmount, Note = line.Note, SequenceReference = line.SequenceReference, MethodReference = line.MethodReference, ReferenceNumber = line.ReferenceNumber };
        }
        return Page();
    }
    public async Task<IActionResult> OnPostEditAsync()
    {
        if (!await CanMutateAsync()) return NotFound();
        if (!ModelState.IsValid) return await LoadAsync() ? Page() : NotFound();
        if (!await db.PaymentAllocations.AnyAsync(x => x.Id == AllocationId && x.PaymentId == PaymentId)) return NotFound();
        return await FinishAsync(await service.EditAllocationAsync(new(AllocationId ?? Guid.Empty, Version, Input.Amount, Input.FeeAmount, Input.DiscountAmount, Input.WriteOffAmount, Input.Note, Input.SequenceReference, Input.MethodReference, Input.ReferenceNumber), User));
    }
    public async Task<IActionResult> OnPostDeleteAsync(Guid allocationId)
    {
        if (!await CanMutateAsync()) return NotFound();
        if (!await db.PaymentAllocations.AnyAsync(x => x.Id == allocationId && x.PaymentId == PaymentId)) return NotFound();
        return await FinishAsync(await service.RemoveAllocationAsync(allocationId, Version, User));
    }
    public async Task<IActionResult> OnPostAddInstrumentAsync()
    {
        if (!await CanMutateAsync()) return NotFound();
        if (!ModelState.IsValid) return await LoadAsync() ? Page() : NotFound();
        return await FinishAsync(await service.CreateInstrumentAsync(new(PaymentId, Version, Instrument.Number, Instrument.BankId, Instrument.IssueDate, Instrument.DueDate, Instrument.Amount, Instrument.Note), User));
    }
    public async Task<IActionResult> OnPostStatusAsync(Guid instrumentId, string status, DateOnly date, string? reason)
    {
        if (!await CanMutateAsync()) return NotFound();
        if (!await db.PaymentInstruments.AnyAsync(x => x.Id == instrumentId && x.PaymentId == PaymentId)) return NotFound();
        return await FinishAsync(await service.ChangeInstrumentStatusAsync(instrumentId, Version, status, date, reason, User));
    }
    private async Task<IActionResult> FinishAsync(PaymentResult result)
    {
        if (result.Succeeded) return RedirectToPage(new { paymentId = result.Id });
        ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        return await LoadAsync() ? Page() : NotFound();
    }
    private async Task<bool> LoadAsync()
    {
        if (!await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.View)) return false;
        Payment = (await PaymentRecordAccess.FindAsync(db, User, PaymentId))!;
        if (Payment is null) return false;
        Version = Payment.Version;
        CanEdit = await CanMutateAsync();
        Lines = await (from allocation in db.PaymentAllocations.AsNoTracking() join item in db.OpenItems.AsNoTracking() on allocation.OpenItemId equals item.Id
            where allocation.PaymentId == PaymentId orderby allocation.LineNumber
            select new Line(allocation.Id, item.SourceNumber, item.DocumentDate, allocation.Amount, allocation.FeeAmount, allocation.DiscountAmount, allocation.WriteOffAmount, allocation.SequenceReference, allocation.MethodReference, allocation.ReferenceNumber)).ToListAsync();
        Instruments = await db.PaymentInstruments.AsNoTracking().Where(x => x.PaymentId == PaymentId).OrderBy(x => x.DueDate).ToListAsync();
        Banks = await db.Banks.AsNoTracking().Where(x => x.IsActive && !x.IsDeleted).OrderBy(x => x.Code).Select(x => new BankOption(x.Id, x.Name)).ToListAsync();
        return true;
    }
    private async Task<bool> CanMutateAsync() =>
        await permissions.HasPermissionAsync(User, PermissionResources.Payment, PermissionActions.Edit) &&
        await PaymentRecordAccess.FindAsync(db, User, PaymentId, PermissionActions.Edit) is not null;
    public sealed record Line(Guid Id, string Invoice, DateOnly InvoiceDate, decimal Amount, decimal Fee, decimal Discount, decimal WriteOff, string? Sequence, string? Method, string? Reference);
    public sealed record BankOption(Guid Id, string Name);
    public sealed class AllocationInput
    {
        public decimal Amount { get; set; }
        public decimal FeeAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal WriteOffAmount { get; set; }
        public string? Note { get; set; }
        public string? SequenceReference { get; set; }
        public string? MethodReference { get; set; }
        public string? ReferenceNumber { get; set; }
    }
    public sealed class InstrumentInput
    {
        public string Number { get; set; } = "";
        public Guid? BankId { get; set; }
        public DateOnly IssueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        public DateOnly DueDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
        public decimal Amount { get; set; }
        public string? Note { get; set; }
    }
}
