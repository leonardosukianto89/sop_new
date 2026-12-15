using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using SOPAPPLICATION.Finance;

namespace SOP.Pages.Payments;

[Authorize]
public sealed class WithholdingModel(IPaymentWithholdingService service, SOPDB.Persistence.ApplicationDbContext db, SOPDB.Security.IPermissionChecker permissions) : PageModel
{
    [BindProperty(SupportsGet = true)] public Guid PaymentId { get; set; }
    [BindProperty(SupportsGet = true)] public Guid? AllocationId { get; set; }
    [BindProperty] public long PaymentVersion { get; set; }
    [BindProperty] public AssessmentInput Input { get; set; } = new();
    public PaymentWithholdingView Document { get; private set; } = null!;
    public string Text(string id, string en) => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "id" ? id : en;
    public string CertificateAction(string action) => action switch
    {
        "Recorded" => Text("Dicatat", "Recorded"), "CorrectionRequired" => Text("Koreksi diperlukan", "Correction required"),
        "CancellationConfirmed" => Text("Pembatalan dikonfirmasi", "Cancellation confirmed"), _ => action
    };

    public async Task<IActionResult> OnGetAsync()
    {
        var error = await LoadAsync(); if (error is not null) return error;
        PaymentVersion = Document.Version;
        Input.TaxDate = Document.PaymentDate; Input.UseDemoCertificate = Document.IsDemoDeployment;
        Input.RequestId = Guid.NewGuid();
        if (AllocationId.HasValue)
        {
            var line = Document.Allocations.SingleOrDefault(x => x.Id == AllocationId);
            if (line is null) return NotFound();
            Input.Consideration = line.SuggestedConsideration ?? 0;
        }
        return Page();
    }

    public async Task<IActionResult> OnPostBppuAsync()
    {
        try
        {
            await SOPDB.Finance.WithholdingReadPolicy.CheckAsync(db, permissions, User, export: true);
            var error = await LoadAsync(); if (error is not null) return error;
            var data = WithholdingBppuXml.Create(Document);
            await new SOPDB.Services.AuditService(db).WriteAsync(User, "EXPORT_WITHHOLDING_XML", SOPDB.Security.PermissionResources.Payment,
                PaymentId.ToString(), "Exported a BPPU XML review file; no external submission.", after: new { Document.Number, Document.IsDemoDeployment, Assessments = Document.Assessments.Count });
            return File(data, "application/xml", (Document.Assessments.Any(x => x.IsDemo) ? "DEMO-" : "") + Document.Number + "-BPPU.xml");
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (InvalidOperationException exception) { ModelState.AddModelError("", exception.Message); var error = await LoadAsync(); return error ?? Page(); }
    }

    public async Task<IActionResult> OnPostAddAsync()
    {
        var error = await LoadAsync(); if (error is not null) return error;
        if (!Document.CanEdit) return Forbid();
        if (!Document.Allocations.Any(x => x.Id == AllocationId)) return NotFound();
        if (!ModelState.IsValid) return Page();
        return await FinishAsync(await service.AddWithholdingAsync(new(AllocationId!.Value, PaymentVersion, Input.TaxCodeId,
            Input.TaxDate, Input.Consideration, Input.BasisReason, Input.UseDemoCertificate, Input.RequestId, Input.IssuerNitku, Input.RecipientNitku), User));
    }

    public async Task<IActionResult> OnPostCancelAsync(Guid withholdingId, string reason)
    {
        var error = await CanChangeAsync(withholdingId); if (error is not null) return error;
        if (!ModelState.IsValid) return Page();
        return await FinishAsync(await service.CancelWithholdingAsync(new(withholdingId, PaymentVersion, reason), User));
    }

    public async Task<IActionResult> OnPostCertificateAsync(Guid withholdingId, long withholdingVersion, string reference,
        DateOnly certificateDate, string? reason, Guid requestId, bool cancellation)
    {
        var error = await CanChangeAsync(withholdingId); if (error is not null) return error;
        if (!ModelState.IsValid) return Page();
        return await FinishAsync(cancellation
            ? await service.ConfirmWithholdingCancellationAsync(new(withholdingId, withholdingVersion, reference, certificateDate, reason ?? "", requestId), User)
            : await service.RecordWithholdingCertificateAsync(new(withholdingId, withholdingVersion, reference, certificateDate, reason, requestId), User));
    }

    private async Task<IActionResult?> CanChangeAsync(Guid id)
    {
        var error = await LoadAsync(); if (error is not null) return error;
        if (!Document.CanEdit) return Forbid();
        return Document.Assessments.Any(x => x.Id == id) ? null : NotFound();
    }
    private async Task<IActionResult?> LoadAsync()
    {
        try { Document = (await service.GetPaymentAsync(PaymentId, User))!; return Document is null ? NotFound() : null; }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }
    private async Task<IActionResult> FinishAsync(PaymentResult result)
    {
        if (result.Succeeded) return RedirectToPage(new { PaymentId });
        ModelState.AddModelError("", SOP.Localization.UiText.Messages(result.Errors ?? []));
        var error = await LoadAsync(); return error ?? Page();
    }
    public sealed class AssessmentInput
    {
        public Guid TaxCodeId { get; set; }
        public DateOnly TaxDate { get; set; }
        public decimal Consideration { get; set; }
        public string? BasisReason { get; set; }
        public bool UseDemoCertificate { get; set; }
        public Guid RequestId { get; set; }
        public string? IssuerNitku { get; set; }
        public string? RecipientNitku { get; set; }
    }
}
