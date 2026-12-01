using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;
using SaigonBite.Core.Accounts;

namespace SaigonBite.Data.Services;

public sealed record KitchenQueueModel(Hub Hub, HubLoad Load, IReadOnlyList<Order> Orders);
public sealed record ShipperBoardModel(string ShipperName, string HubName, IReadOnlyList<Order> Active, IReadOnlyList<Order> History);
public sealed record ShipperOption(int Id, string Name, int HubId);

/// <summary>UC6: kitchen steps, shipper assignment and delivery. Every status change goes through OrderStateMachine (BR15).</summary>
public sealed class FulfilmentService
{
    private readonly AppDbContext _db;
    private readonly OrderStateMachine _sm;
    private readonly IClock _clock;
    private readonly AuthorizationService _auth;
    private readonly HubLoadService _load;
    private readonly PaymentMethodRegistry? _payments;

    public FulfilmentService(AppDbContext db, OrderStateMachine sm, IClock clock, AuthorizationService auth, HubLoadService load,
                             PaymentMethodRegistry? payments = null)
    { _db = db; _sm = sm; _clock = clock; _auth = auth; _load = load; _payments = payments; }

    private Order Load(int id) => _db.Orders
        .Include(o => o.Customer).Include(o => o.Payment).Include(o => o.History)
        .FirstOrDefault(o => o.Id == id) ?? throw new BusinessRuleException("FR3", "Order not found.");

    // ---------------- Kitchen
    public KitchenQueueModel KitchenQueue(Actor actor)
    {
        _auth.EnsureRole(actor, Role.KitchenStaff);
        if (actor.HubId is not int hubId) throw new BusinessRuleException("FR3", "This kitchen account is not linked to a hub.");
        var hub = _db.Hubs.Single(h => h.Id == hubId);
        var orders = _db.Orders
            .Include(o => o.Customer).Include(o => o.Lines).ThenInclude(l => l.MenuItem)
            .Where(o => o.HubId == hubId &&
                (o.Status == OrderStatus.Placed || o.Status == OrderStatus.Confirmed ||
                 o.Status == OrderStatus.Preparing || o.Status == OrderStatus.Ready))
            .OrderBy(o => o.PlacedAt).AsSplitQuery().ToList();
        return new KitchenQueueModel(hub, _load.GetLoad(hubId), orders);
    }

    public void Confirm(Actor actor, int orderId) { var o = Load(orderId); _sm.Transition(o, OrderStatus.Confirmed, actor, _clock.Now); _db.SaveChanges(); }
    public void Prepare(Actor actor, int orderId) { var o = Load(orderId); _sm.Transition(o, OrderStatus.Preparing, actor, _clock.Now); _db.SaveChanges(); }

    /// <summary>Ready: a shipper is assigned automatically (A-01): the active shipper of the hub with the fewest active deliveries.</summary>
    public void MarkReady(Actor actor, int orderId)
    {
        var o = Load(orderId);
        _sm.Transition(o, OrderStatus.Ready, actor, _clock.Now);
        var best = _db.Users.OfType<Shipper>()
            .Where(s => s.IsActive && s.HubId == o.HubId).OrderBy(s => s.Id).ToList()
            .Select(s => new { s.Id, N = _db.Orders.Count(x => x.AssignedShipperId == s.Id &&
                    (x.Status == OrderStatus.Ready || x.Status == OrderStatus.OutForDelivery)) })
            .OrderBy(x => x.N).ThenBy(x => x.Id).FirstOrDefault();
        o.AssignedShipperId = best?.Id;
        _db.SaveChanges();
    }

    // ---------------- Admin: manual (re)assignment
    public IReadOnlyList<ShipperOption> ListShippers(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Admin);
        return _db.Users.OfType<Shipper>()
            .Where(s => s.IsActive && s.HubId != null)
            .OrderBy(s => s.FullName)
            .Select(s => new ShipperOption(s.Id, s.FullName, s.HubId!.Value))
            .ToList();
    }

    public void AssignShipper(Actor actor, int orderId, int shipperId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var o = Load(orderId);
        if (o.Status != OrderStatus.Ready) throw new BusinessRuleException("BR15", "A shipper can only be (re)assigned while the order is Ready.");
        var s = _db.Users.OfType<Shipper>().FirstOrDefault(x => x.Id == shipperId && x.IsActive);
        if (s is null || s.HubId != o.HubId) throw new BusinessRuleException("A-01", "Choose an active shipper of the order's hub.");
        o.AssignedShipperId = s.Id;
        _db.SaveChanges();
    }

    // ---------------- Shipper
    public ShipperBoardModel ShipperBoard(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Shipper);
        var me = _db.Users.OfType<Shipper>().Single(s => s.Id == actor.UserId);
        var hubName = _db.Hubs.Where(h => h.Id == me.HubId).Select(h => h.Name).FirstOrDefault() ?? "";
        var mine = _db.Orders.Include(o => o.Customer).Include(o => o.Payment).Where(o => o.AssignedShipperId == actor.UserId);
        var active = mine.Where(o => o.Status == OrderStatus.Ready || o.Status == OrderStatus.OutForDelivery).OrderBy(o => o.PlacedAt).ToList();
        var history = mine.Where(o => o.Status == OrderStatus.Delivered || o.Status == OrderStatus.Failed)
            .OrderByDescending(o => o.PlacedAt).Take(20).ToList();
        return new ShipperBoardModel(me.FullName, hubName, active, history);
    }

    public void PickUp(Actor actor, int orderId) { var o = Load(orderId); _sm.Transition(o, OrderStatus.OutForDelivery, actor, _clock.Now); _db.SaveChanges(); }

    /// <summary>FR20: a COD order can only become Delivered after the shipper confirmed the cash.</summary>
    public void MarkDelivered(Actor actor, int orderId, bool cashCollected)
    {
        var o = Load(orderId);
        var before = o.CashCollected;
        o.CashCollected = cashCollected;
        try { _sm.Transition(o, OrderStatus.Delivered, actor, _clock.Now); }
        catch { o.CashCollected = before; throw; }
        _db.SaveChanges();
    }

    /// <summary>
    /// A-02 (revised): a failed delivery stores the reason, and an online-paid order is refunded in full (simulated),
    /// like a cancellation (BR16). A Cash on Delivery order has nothing to refund because no cash was collected.
    /// </summary>
    public void ReportFailed(Actor actor, int orderId, string? reason)
    {
        var o = Load(orderId);
        _sm.Transition(o, OrderStatus.Failed, actor, _clock.Now, reason);

        if (_payments is not null && o.Payment is { Status: PaymentStatus.Paid } payment)
        {
            var method = _payments.Resolve(o.PaymentMethodCode, o.Customer!.CustomerType, o.Total);
            var refund = method.Refund(payment.Amount);
            payment.Status = refund.Status;
            payment.RefundedAmount = payment.Amount;
        }
        _db.SaveChanges();
    }
}
