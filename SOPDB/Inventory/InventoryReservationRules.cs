using System.Linq.Expressions;
using SOPMODEL.Entities.Inventory;

namespace SOPDB.Inventory;

public static class InventoryReservationRules
{
    // Expiry is an atomic release operation; a read never silently frees a held quantity.
    public static readonly Expression<Func<InventoryReservation, bool>> Open = x =>
        InventoryReservationStatuses.Open.Contains(x.Status) &&
        x.ReservedQuantity > x.ConsumedQuantity + x.ReleasedQuantity;

    public static decimal Remaining(InventoryReservation reservation) =>
        reservation.ReservedQuantity - reservation.ConsumedQuantity - reservation.ReleasedQuantity;

    public static bool HasValidQuantities(InventoryReservation reservation) =>
        reservation.RequestedQuantity > 0 && reservation.ReservedQuantity > 0 &&
        reservation.ReservedQuantity <= reservation.RequestedQuantity &&
        reservation.ConsumedQuantity >= 0 && reservation.ReleasedQuantity >= 0 && Remaining(reservation) >= 0;

    public static void RefreshStatus(InventoryReservation reservation)
    {
        reservation.Status = Remaining(reservation) <= 0
            ? reservation.ConsumedQuantity >= reservation.ReservedQuantity
                ? InventoryReservationStatuses.Consumed : InventoryReservationStatuses.Released
            : reservation.ConsumedQuantity > 0 ? InventoryReservationStatuses.PartiallyConsumed
            : reservation.ReleasedQuantity > 0 ? InventoryReservationStatuses.PartiallyReleased
            : InventoryReservationStatuses.Active;
    }
}
