using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Finance;
using SOPMODEL.Entities.Purchasing;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private void ValidatePurchaseRfqs()
    {
        foreach (var entry in ChangeTracker.Entries().Where(x => x.Entity is PurchaseRfqDecision or RfqPurchaseOrderLink or RfqSupplierInvitation or SupplierBid or SupplierBidLine))
            if (entry.State is EntityState.Modified or EntityState.Deleted)
                throw new InvalidOperationException("Issued RFQ invitations, supplier responses, decisions and order links are immutable.");
        foreach (var entry in ChangeTracker.Entries<PurchaseRfq>())
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("RFQ history cannot be deleted.");
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var rfq = entry.Entity;
            if (rfq.RequestDate == default || rfq.ResponseDeadline < rfq.RequestDate || rfq.Version < 1 || rfq.CreatedBy == Guid.Empty ||
                rfq.RequestHash.Length != 64 || string.IsNullOrWhiteSpace(rfq.Number) || string.IsNullOrWhiteSpace(rfq.Title) || string.IsNullOrWhiteSpace(rfq.IdempotencyKey))
                throw new InvalidOperationException("RFQ identity, dates or request snapshot is invalid.");
            if (entry.State == EntityState.Added && rfq.Status != "Draft") throw new InvalidOperationException("An RFQ must start as Draft.");
            if (entry.State == EntityState.Modified)
            {
                foreach (var name in new[] { nameof(rfq.Number), nameof(rfq.BranchId), nameof(rfq.DepartmentId), nameof(rfq.WarehouseId), nameof(rfq.BaseCurrencyId),
                    nameof(rfq.CreatedAt), nameof(rfq.CreatedBy), nameof(rfq.IdempotencyKey), nameof(rfq.RequestHash), nameof(rfq.RequestDate), nameof(rfq.ResponseDeadline) })
                    if (entry.Property(name).IsModified) throw new InvalidOperationException("RFQ source and identity snapshots are immutable.");
                var previous = entry.OriginalValues.GetValue<string>(nameof(rfq.Status));
                if (entry.Property(x => x.Status).IsModified && !(previous switch {
                    "Draft" => rfq.Status is "Issued" or "Cancelled",
                    "Issued" or "Rejected" or "RevisionRequested" => rfq.Status is "PendingApproval" or "Cancelled",
                    "PendingApproval" => rfq.Status is "Awarded" or "Rejected" or "RevisionRequested" or "Cancelled",
                    "Awarded" or "PartiallyOrdered" => rfq.Status is "PartiallyOrdered" or "Completed",
                    _ => false })) throw new InvalidOperationException("The RFQ status transition is invalid.");
                if (previous is "PendingApproval" or "Awarded" or "PartiallyOrdered" or "Completed" &&
                    new[] { nameof(rfq.SelectedBidId), nameof(rfq.SelectionReason), nameof(rfq.ComparisonSnapshotJson) }.Any(x => entry.Property(x).IsModified))
                    throw new InvalidOperationException("A submitted selection snapshot cannot be changed.");
            }
            if (rfq.Status is "PendingApproval" or "Awarded" or "PartiallyOrdered" or "Completed" &&
                (!rfq.SelectedBidId.HasValue || string.IsNullOrWhiteSpace(rfq.SelectionReason) || !rfq.SubmittedAt.HasValue || !rfq.SubmittedBy.HasValue))
                throw new InvalidOperationException("A submitted RFQ requires a selected bid, decision reason and submission identity.");
        }
        foreach (var entry in ChangeTracker.Entries<PurchaseRfqLine>())
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("RFQ source lines cannot be deleted.");
            if (entry.State is not (EntityState.Added or EntityState.Modified)) continue;
            var line = entry.Entity;
            if (line.RequestedQuantity <= 0 || line.ConversionFactorToBase <= 0 || line.OrderedQuantity < 0 || line.OrderedQuantity > line.RequestedQuantity ||
                line.Version < 1 || line.SourceLineVersion < 1 || line.LineNumber < 1 || string.IsNullOrWhiteSpace(line.Uom))
                throw new InvalidOperationException("RFQ quantities, UOM or source version is invalid.");
            if (entry.State == EntityState.Modified && entry.Properties.Any(x => x.IsModified && x.Metadata.Name is not (nameof(line.OrderedQuantity) or nameof(line.Version))))
                throw new InvalidOperationException("RFQ demand and conversion snapshots are immutable.");
        }
        foreach (var entry in ChangeTracker.Entries<SupplierBid>().Where(x => x.State == EntityState.Added))
        {
            var bid = entry.Entity;
            if (bid.Status != "Submitted" || bid.CreatedBy == Guid.Empty || bid.SubmittedBy != bid.CreatedBy || !bid.SubmittedAt.HasValue || bid.ExchangeRateToBase <= 0 ||
                bid.RevisionNumber < 1 || bid.Version < 1 || bid.QuotationDate == default || bid.ValidUntil < bid.QuotationDate ||
                bid.CurrencyDigitsSnapshot is < 0 or > 6 || string.IsNullOrWhiteSpace(bid.CurrencyCodeSnapshot) || bid.RequestHash.Length != 64 ||
                string.IsNullOrWhiteSpace(bid.IdempotencyKey) || string.IsNullOrWhiteSpace(bid.SupplierReference))
                throw new InvalidOperationException("A supplier response requires submitted commercial and request snapshots.");
            TaxCalculationSnapshot snapshot;
            try { snapshot = JsonSerializer.Deserialize<TaxCalculationSnapshot>(bid.TaxSnapshotJson) ?? throw new JsonException(); }
            catch (JsonException) { throw new InvalidOperationException("The supplier tax snapshot is invalid."); }
            if (snapshot.TaxDate != bid.QuotationDate || snapshot.CurrencyCode != bid.CurrencyCodeSnapshot || snapshot.CurrencyDigits != bid.CurrencyDigitsSnapshot ||
                snapshot.NetAmount != bid.NetAmount || snapshot.TaxAmount != bid.TaxAmount || snapshot.TotalAmount + bid.FreightAmount != bid.TotalAmount || snapshot.WithholdingAmount != 0)
                throw new InvalidOperationException("Supplier response totals do not match the dated tax snapshot.");
        }
        foreach (var entry in ChangeTracker.Entries<SupplierBidLine>().Where(x => x.State == EntityState.Added))
        {
            var line = entry.Entity;
            if (line.Quantity <= 0 || line.UnitPrice < 0 || line.DiscountAmount < 0 || line.TaxAmount < 0 || line.ConversionFactorToBase <= 0 || line.LeadTimeDays < 0 ||
                line.DiscountAmount > line.Quantity * line.UnitPrice || line.LineTotal < 0) throw new InvalidOperationException("Supplier response line amounts are invalid.");
        }
        foreach (var entry in ChangeTracker.Entries<PurchaseRfqDecision>().Where(x => x.State == EntityState.Added))
            if (entry.Entity.ActorId == Guid.Empty || entry.Entity.DocumentVersion < 1 || entry.Entity.RequestHash.Length != 64 || string.IsNullOrWhiteSpace(entry.Entity.IdempotencyKey))
                throw new InvalidOperationException("RFQ decision identity and idempotency are required.");
    }
}
