using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Printing;
using SOPDB.Finance;
using SOPDB.Services;

namespace SOPDB.Printing;

public sealed partial class DocumentPrintService
{
    private async Task<PrintDocument?> WithholdingAsync(ClaimsPrincipal user, Guid id, CancellationToken token)
    {
        await WithholdingReadPolicy.CheckAsync(db, permissionChecker, user, token: token);
        var paymentId = await db.PaymentWithholdings.AsNoTracking().Where(x => x.Id == id).Select(x => (Guid?)x.PaymentId).SingleOrDefaultAsync(token);
        if (!paymentId.HasValue) return null;
        var payment = await new PaymentWithholdingService(db, permissionChecker, new MasterCodeService(db), new AuditService(db)).GetPaymentAsync(paymentId.Value, user, token);
        var assessment = payment?.Assessments.SingleOrDefault(x => x.Id == id);
        if (payment is null || assessment is null) return null;
        var title = assessment.IsDemo ? "DEMO — WITHHOLDING EVIDENCE" : "INTERNAL WITHHOLDING RECORD";
        var warning = assessment.IsDemo ? "Local simulation with unverified taxpayer identities. This document is not issued by or sent to the tax authority." :
            "Internal ERP record. The original certificate is issued externally by the tax authority; refer to the recorded certificate reference.";
        var document = Doc("payment-withholding", id, title, assessment.Number, assessment.Status, assessment.TaxDate, warning);
        // Identity-only company presentation: addresses and contact fields have
        // separate permissions and are not required by this read model.
        var inbound = payment.Direction == "Inbound";
        document.Company = new PrintParty(inbound ? assessment.RecipientName : assessment.IssuerName, null, null, null,
            inbound ? assessment.RecipientTaxId : assessment.IssuerTaxId);
        document.Currency = payment.Currency;
        Field(document, "Payment", payment.Number); Field(document, "Source invoice", assessment.SourceNumber);
        Field(document, "Tax Code / Object", Join(assessment.TaxCode, assessment.GovernmentCode));
        Field(document, "Tax recognition date", Date(assessment.TaxDate)); Field(document, "Payment date", Date(payment.PaymentDate));
        Field(document, "Issuer", assessment.IssuerName); Field(document, "Issuer Tax ID", assessment.IssuerTaxId); Field(document, "Issuer NITKU", assessment.IssuerNitku);
        Field(document, "Recipient", assessment.RecipientName); Field(document, "Recipient Tax ID", assessment.RecipientTaxId); Field(document, "Recipient NITKU", assessment.RecipientNitku);
        Field(document, "Tax rate", assessment.RatePercentage.ToString("0.####") + "%"); Field(document, "Account", assessment.Account);
        Field(document, "Basis explanation", assessment.BasisReason);
        Field(document, "Rounding policy", assessment.RoundingReference);
        if (assessment.ReversalDate.HasValue) Field(document, "Accounting reversal", Date(assessment.ReversalDate.Value) + " · " + assessment.CorrectionReason);
        document.Columns.AddRange([new("Sequence", true), new("Action"), new("Certificate reference"), new("Date"), new("Evidence / reason")]);
        foreach (var item in assessment.Certificates) document.Rows.Add([item.Sequence.ToString(), item.Action switch { "CorrectionRequired" => "Correction required", "CancellationConfirmed" => "Cancellation confirmed", _ => item.Action }, item.Reference ?? "", Date(item.Date), (item.IsDemo ? "DEMO · " : "") + item.Reason]);
        document.Totals.Add(new("Taxable consideration", Money(assessment.Consideration)));
        document.Totals.Add(new("Taxable base", Money(assessment.TaxableBase)));
        document.Totals.Add(new("Withholding", Money(assessment.Amount)));
        document.Totals.Add(new("Payment gross", Money(payment.Gross)));
        document.Totals.Add(new("Payment withholding", Money(payment.Withheld)));
        document.Totals.Add(new("Payment bank fee", Money(payment.BankFee)));
        document.Totals.Add(new("Payment cash", Money(payment.Cash)));
        document.Signatures = [];
        return document;
    }
}
