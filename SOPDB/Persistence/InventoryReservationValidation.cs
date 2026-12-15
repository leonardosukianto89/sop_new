using Microsoft.EntityFrameworkCore;
using SOPDB.Inventory;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Persistence;

public partial class ApplicationDbContext
{
    private void ValidateInventoryReservationMutations()
    {
        foreach (var entry in ChangeTracker.Entries<InventoryReservation>().Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            if (entry.State == EntityState.Deleted) throw new InvalidOperationException("Reservation history cannot be physically deleted. Release the remaining quantity.");
            if (!InventoryReservationRules.HasValidQuantities(entry.Entity) || !InventoryReservationStatuses.All.Contains(entry.Entity.Status) || entry.Entity.Version <= 0)
                throw new InvalidOperationException("Reservation quantities or status are invalid.");
            var remaining = InventoryReservationRules.Remaining(entry.Entity);
            if (InventoryReservationStatuses.Open.Contains(entry.Entity.Status) != (remaining > 0))
                throw new InvalidOperationException("Reservation status must agree with its remaining quantity.");
            if (entry.State == EntityState.Modified)
            {
                if (entry.Entity.Version <= entry.OriginalValues.GetValue<long>(nameof(InventoryReservation.Version)))
                    throw new InvalidOperationException("Reservation mutation requires a new version.");
                foreach (var name in new[] { "ProductId", "WarehouseId", "StockLotSerialId", "SourceType", "SourceNumber", "RequestedQuantity", "ReservedQuantity", "CreatedAt", "Number" })
                    if (entry.Property(name).IsModified) throw new InvalidOperationException("Reservation source and original quantity are immutable.");
                if (entry.Entity.ConsumedQuantity < entry.OriginalValues.GetValue<decimal>(nameof(InventoryReservation.ConsumedQuantity)) ||
                    entry.Entity.ReleasedQuantity < entry.OriginalValues.GetValue<decimal>(nameof(InventoryReservation.ReleasedQuantity)))
                    throw new InvalidOperationException("Consumed and released quantities cannot be restored.");
            }
        }
    }
}
