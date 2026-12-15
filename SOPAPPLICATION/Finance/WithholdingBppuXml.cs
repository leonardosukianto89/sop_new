using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace SOPAPPLICATION.Finance;

/// <summary>Normal domestic PPh 23 maintenance-service BPPU, without tax facilities. No network submission.</summary>
public static class WithholdingBppuXml
{
    public static byte[] Create(PaymentWithholdingView payment)
    {
        if (payment.Direction != "Outbound" || payment.Status != "Posted" || payment.Currency != "IDR")
            throw new InvalidOperationException("BPPU XML requires a Posted IDR supplier payment. Customer certificates are supplied by the customer.");
        var records = payment.Assessments.Where(x => x.Status == "Posted").ToArray();
        if (records.Length == 0) throw new InvalidOperationException("The payment has no Posted withholding assessments.");
        var demo = records[0].IsDemo;
        if (records.Any(x => x.IsDemo != demo || x.IssuerTaxId != records[0].IssuerTaxId))
            throw new InvalidOperationException("Export one withholding issuer and evidence mode per BPPU XML file.");
        XNamespace xsi = "http://www.w3.org/2001/XMLSchema-instance";
        string Decimal(decimal amount) => amount.ToString("0.############################", CultureInfo.InvariantCulture);
        var list = new XElement("ListOfBpu");
        foreach (var row in records)
        {
            if (row.GovernmentCode != "24-104-24" || row.RatePercentage != 2 || row.BaseNumerator != 1 || row.BaseDenominator != 1 ||
                row.TaxableBase != decimal.Round(row.Consideration, 0, MidpointRounding.AwayFromZero) || row.Amount != decimal.Round(row.TaxableBase * .02m, 0, MidpointRounding.AwayFromZero))
                throw new InvalidOperationException("This BPPU adapter covers normal domestic computer hardware/software maintenance, object 24-104-24 at 2%, without a tax facility. Use the tax register for other treatments.");
            if (row.Certificates.Any(x => x.Action == "Recorded" && !x.IsDemo))
                throw new InvalidOperationException("An external certificate reference is already recorded. Correct that certificate in the tax system instead of importing another normal certificate.");
            string Place(string? nitku, string tin)
            {
                if (demo && string.IsNullOrWhiteSpace(nitku)) return new string('0', 22);
                var normalized = tin.Length == 15 ? "0" + tin : tin;
                if (nitku is null || nitku.Length != 22 || nitku.Any(c => c is < '0' or > '9') || !nitku.StartsWith(normalized, StringComparison.Ordinal) ||
                    !demo && tin.All(c => c == '0')) throw new InvalidOperationException("Complete and verify the issuer and recipient taxpayer identities and matching 22-digit NITKU before exporting real BPPU XML.");
                return nitku;
            }
            list.Add(new XElement("Bpu",
                new XElement("TaxPeriodMonth", row.TaxDate.Month), new XElement("TaxPeriodYear", row.TaxDate.Year),
                new XElement("CounterpartTin", row.RecipientTaxId), new XElement("IDPlaceOfBusinessActivityOfIncomeRecipient", Place(row.RecipientNitku, row.RecipientTaxId)),
                new XElement("TaxCertificate", "N/A"), new XElement("TaxObjectCode", row.GovernmentCode), new XElement("TaxBase", Decimal(row.TaxableBase)),
                new XElement("Rate", Decimal(row.RatePercentage)), new XElement("Document", "CommercialInvoice"), new XElement("DocumentNumber", row.SourceNumber),
                new XElement("DocumentDate", payment.Allocations.Single(x => x.Id == row.AllocationId).InvoiceDate.ToString("yyyy-MM-dd")),
                new XElement("IDPlaceOfBusinessActivity", Place(row.IssuerNitku, row.IssuerTaxId)), new XElement("GovTreasurerOpt", "N/A"),
                new XElement("SP2DNumber", new XAttribute(xsi + "nil", "true")), new XElement("WithholdingDate", row.TaxDate.ToString("yyyy-MM-dd"))));
        }
        var document = new XDocument(new XDeclaration("1.0", "utf-8", null),
            new XComment(demo ? "DEMO ONLY. Locally simulated identities and evidence. Not for submission to the tax authority." :
                "ERP export for review before external import. Not an issued certificate or proof of acceptance by Coretax."),
            new XElement("BpuBulk", new XAttribute(XNamespace.Xmlns + "xsi", xsi), new XElement("TIN", records[0].IssuerTaxId), list));
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true })) document.Save(writer);
        return stream.ToArray();
    }
}
