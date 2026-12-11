using SaigonBite.Core.Domain;

namespace SaigonBite.Data.Services;

/// <summary>
/// Shipper auto-assignment (A-01), shared by every code path that can make a shipper available.
/// An order that became Ready while its hub had no active shipper keeps AssignedShipperId = null;
/// AssignWaitingOrders hands those orders out as soon as a shipper exists (created, moved to the hub,
/// reactivated, or simply opening the shipper board).
/// </summary>
public static class ShipperDispatch
{
    /// <summary>The active shipper of the hub with the fewest active deliveries (ties: lowest Id), or null if none.</summary>
    public static int? PickShipper(AppDbContext db, int hubId)
    {
        var best = db.Users.OfType<Shipper>()
            .Where(s => s.IsActive && s.HubId == hubId).OrderBy(s => s.Id).ToList()
            .Select(s => new
            {
                s.Id,
                N = db.Orders.Count(x => x.AssignedShipperId == s.Id &&
                        (x.Status == OrderStatus.Ready || x.Status == OrderStatus.OutForDelivery))
            })
            .OrderBy(x => x.N).ThenBy(x => x.Id).FirstOrDefault();
        return best?.Id;
    }

    /// <summary>Assigns every Ready order of the hub that has no shipper yet. Saves; returns how many were assigned.</summary>
    public static int AssignWaitingOrders(AppDbContext db, int hubId)
    {
        var waiting = db.Orders
            .Where(o => o.HubId == hubId && o.Status == OrderStatus.Ready && o.AssignedShipperId == null)
            .OrderBy(o => o.PlacedAt).ToList();
        int assigned = 0;
        foreach (var o in waiting)
        {
            var shipperId = PickShipper(db, hubId);
            if (shipperId is null) break;          // still nobody to give them to
            o.AssignedShipperId = shipperId;
            db.SaveChanges();                      // so the next PickShipper sees the new load
            assigned++;
        }
        return assigned;
    }
}
