using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPDB.Finance;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Finance;

namespace SOPDB.Reporting;

public sealed partial class FinancialReports
{
    private async Task<ReportTable> WithholdingAsync(FinancialReportRequest request, ClaimsPrincipal user, bool export, CancellationToken token)
    {
        if (request.From > request.To) throw new InvalidOperationException("Start date must not exceed end date.");
        if (request.DepartmentId.HasValue) throw new InvalidOperationException("Withholding has no department dimension. Filter by branch and tax recognition date.");
        foreach (var resource in new[] { PermissionResources.Reporting, PermissionResources.GeneralJournal, PermissionResources.Branch })
            if (!await permissions.HasPermissionAsync(user, resource, PermissionActions.View) || export && resource != PermissionResources.Branch &&
                !await permissions.HasPermissionAsync(user, resource, PermissionActions.Export)) throw new UnauthorizedAccessException();
        await WithholdingReadPolicy.CheckAsync(db, permissions, user, export: export, token: token);
        if (await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Branch, token))
        {
            var policy = await new FieldAccessService(db).GetPolicyAsync(user, PermissionResources.Branch, cancellationToken: token);
            foreach (var key in new[] { "code", "name" })
                if (!policy.Rules.TryGetValue(key, out var rule) || !rule.TableVisible || rule.IsSensitive && !rule.CanViewUnmasked || export &&
                    !await db.FieldDefinitions.AnyAsync(x => x.Resource == PermissionResources.Branch && x.FieldKey == key && x.IsActive && x.IsExportable, token)) throw new UnauthorizedAccessException();
        }
        using var scope = new RecordCommandScope(db, PermissionResources.Payment, export ? PermissionActions.Export : PermissionActions.View);
        var data = await (from tax in db.PaymentWithholdings.AsNoTracking()
            join payment in db.Payments.AsNoTracking() on tax.PaymentId equals payment.Id
            join branch in db.Branches.AsNoTracking() on payment.BranchId equals branch.Id
            join currency in db.Currencies.AsNoTracking() on tax.CurrencyId equals currency.Id
            where tax.TaxDate >= request.From && tax.TaxDate <= request.To && tax.ArchiveKey == Guid.Empty &&
                (tax.Status == PaymentWithholdingStatuses.Posted || tax.Status == PaymentWithholdingStatuses.Reversed) &&
                (!request.BranchId.HasValue || payment.BranchId == request.BranchId)
            orderby tax.TaxDate, tax.Number
            select new { Tax = tax, Payment = payment, Branch = branch.Code + " · " + branch.Name, Currency = currency.CurrencyCode }).Take(5001).ToArrayAsync(token);
        if (data.Length > 5000) throw new InvalidOperationException("Narrow the date or branch filter; the withholding register supports at most 5000 assessments per export.");
        var ids = data.Select(x => x.Tax.Id).ToArray();
        var certificates = await db.WithholdingCertificateEvents.AsNoTracking().Where(x => ids.Contains(x.PaymentWithholdingId) && x.EffectiveDate <= request.To)
            .OrderBy(x => x.Sequence).ToArrayAsync(token);
        var rows = data.Select(x =>
        {
            var t = x.Tax; var p = x.Payment;
            var certificate = certificates.LastOrDefault(c => c.PaymentWithholdingId == t.Id && c.Action == WithholdingCertificateActions.Recorded);
            var correction = certificates.LastOrDefault(c => c.PaymentWithholdingId == t.Id && c.Action != WithholdingCertificateActions.Recorded);
            var reversed = t.ReversalDate.HasValue && t.ReversalDate <= request.To;
            var snapshot = System.Text.Json.JsonSerializer.Deserialize<SOPAPPLICATION.Finance.TaxCalculationSnapshot>(t.TaxSnapshotJson)!;
            return Row(("Branch", x.Branch), ("Tax Date", t.TaxDate), ("Payment", p.Number), ("Assessment", t.Number), ("Document", t.SourceNumber),
                ("Direction", p.Direction), ("Currency", x.Currency), ("Gross Allocation", t.GrossAllocationAmount), ("Consideration", t.ConsiderationAmount),
                ("Taxable Base", t.TaxableBase), ("Rate", snapshot.Components.Single().Rule.RatePercentage), ("Withholding", t.Amount),
                ("Net Allocation", t.GrossAllocationAmount - t.Amount), ("Reversed Withholding", reversed ? t.Amount : 0m), ("Effective Withholding", reversed ? 0m : t.Amount),
                ("Tax Code", t.TaxCode), ("Tax Object", t.GovernmentCode), ("Issuer", t.IssuerName), ("Issuer Tax ID", t.IssuerTaxId),
                ("Recipient", t.RecipientName), ("Recipient Tax ID", t.RecipientTaxId), ("Certificate", certificate?.Reference),
                ("Certificate Action", correction?.Action ?? certificate?.Action ?? "AwaitingCertificate"), ("Status", reversed ? "Reversed" : "Posted"),
                ("Evidence", t.UseDemoCertificate ? "DEMO" : "Recorded externally"), ("PaymentId", p.Id), ("BranchId", p.BranchId));
        }).ToArray();
        await new AuditService(db).WriteAsync(user, export ? "EXPORT" : "PREVIEW", PermissionResources.Reporting, null,
            "Withholding tax register", after: new { request.From, request.To, request.BranchId, Rows = rows.Length }, cancellationToken: token);
        return new(["Branch", "Tax Date", "Payment", "Assessment", "Document", "Direction", "Currency", "Gross Allocation", "Consideration", "Taxable Base", "Rate",
            "Withholding", "Net Allocation", "Reversed Withholding", "Effective Withholding", "Tax Code", "Tax Object", "Issuer", "Issuer Tax ID", "Recipient", "Recipient Tax ID",
            "Certificate", "Certificate Action", "Status", "Evidence"], rows);
    }
}
