using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;

namespace SaigonBite.Data.Services;

public sealed record OrderLineRequest(int MenuItemId, int Quantity);
public sealed record OrderRequest(int HubId, IReadOnlyList<OrderLineRequest> Lines, string? DeliveryAddress,
                                  decimal DistanceKm, string? VoucherCode, string? PaymentMethodCode);
public sealed record PreviewLine(int MenuItemId, string Name, string Brand, int Quantity, decimal UnitPrice)
{
    public decimal LineSubtotal => UnitPrice * Quantity;
}
public sealed record PaymentOption(string Code, string Name);
public sealed record OrderPreview(string HubName, PriceBreakdown Price, IReadOnlyList<PreviewLine> Lines,
                                  IReadOnlyList<PaymentOption> PaymentOptions, string? VoucherMessage);

/// <summary>
/// UC1 orchestrator (CRC: OrderService). Asks HubLoadService for the load, PricingService for the price,
/// the payment class chosen by customer type for the payment, and saves everything in ONE SaveChanges (NFR6).
/// </summary>
public sealed class OrderService
{
    private readonly AppDbContext _db;
    private readonly IPricingService _pricing;
    private readonly HubLoadService _load;
    private readonly SettingsService _settings;
    private readonly PaymentMethodRegistry _payments;
    private readonly OrderStateMachine _sm;
    private readonly IClock _clock;
    private readonly AuthorizationService _auth;

    public OrderService(AppDbContext db, IPricingService pricing, HubLoadService load, SettingsService settings,
        PaymentMethodRegistry payments, OrderStateMachine sm, IClock clock, AuthorizationService auth)
    {
        _db = db; _pricing = pricing; _load = load; _settings = settings;
        _payments = payments; _sm = sm; _clock = clock; _auth = auth;
    }

    private sealed record Computed(Hub Hub, List<(MenuItem Item, int Qty)> Items, PriceBreakdown Price,
                                   Voucher? Voucher, string? VoucherMessage, HubLoad Load, bool Rain, DateTime PlacedAt);

    private Customer GetCustomer(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Customer);
        return _db.Users.OfType<Customer>().FirstOrDefault(c => c.Id == actor.UserId && c.IsActive)
               ?? throw new BusinessRuleException("FR3", "Customer account not found or deactivated.");
    }

    /// <summary>BR12: quantity limits, and only Available items of brands that the hub operates.</summary>
    private List<(MenuItem Item, int Qty)> ResolveItems(Hub hub, IReadOnlyList<OrderLineRequest> lines)
    {
        PricingRules.ValidateLines(lines.Select(l => l.Quantity).ToList());
        var brandIds = hub.HubBrands.Select(x => x.BrandId).ToHashSet();
        var ids = lines.Select(l => l.MenuItemId).ToList();
        var items = _db.MenuItems.Include(m => m.Brand).Where(m => ids.Contains(m.Id)).ToList();

        var result = new List<(MenuItem Item, int Qty)>();
        foreach (var l in lines)
        {
            var item = items.FirstOrDefault(i => i.Id == l.MenuItemId);
            if (item is null || !item.IsActive || !item.IsAvailable || item.Brand is null
                || !item.Brand.IsActive || !brandIds.Contains(item.BrandId))
                throw new BusinessRuleException("BR12", "An item in the cart is not available at this hub.");
            result.Add((item, l.Quantity));
        }
        return result;
    }

    private Computed Compute(OrderRequest req)
    {
        var hub = _db.Hubs.Include(h => h.HubBrands).FirstOrDefault(h => h.Id == req.HubId && h.IsActive)
                  ?? throw new BusinessRuleException("FR5", "This hub does not exist or is not active.");
        var items = ResolveItems(hub, req.Lines);
        var s = items.Sum(x => x.Item.Price * x.Qty);
        var load = _load.GetLoad(hub.Id);          // excludes the order being placed (FR6)
        var rain = _settings.IsHeavyRain();
        var placedAt = _clock.Now;                 // taken once (A-05)

        Voucher? voucher = null;
        string? vmsg = null;
        var code = req.VoucherCode?.Trim();
        if (!string.IsNullOrEmpty(code))
        {
            var upper = code.ToUpper();
            voucher = _db.Vouchers.FirstOrDefault(v => v.Code.ToUpper() == upper);
            if (voucher is null) vmsg = "Voucher code not found.";
        }

        PriceBreakdown price;
        try
        {
            price = _pricing.Calculate(new PricingInput(s, req.DistanceKm, placedAt, load, rain, voucher?.ToInfo()));
        }
        catch (BusinessRuleException ex) when (ex.Rule == "BR9" && voucher is not null)
        {
            // Alternate flow A1: an invalid voucher shows a message and the order continues without it.
            vmsg = ex.Message;
            voucher = null;
            price = _pricing.Calculate(new PricingInput(s, req.DistanceKm, placedAt, load, rain, null));
        }
        return new Computed(hub, items, price, voucher, vmsg, load, rain, placedAt);
    }

    public OrderPreview Preview(Actor actor, OrderRequest req)
    {
        var customer = GetCustomer(actor);
        var c = Compute(req);
        var options = _payments.GetAvailable(customer.CustomerType, c.Price.Total)
            .Select(m => new PaymentOption(m.Code, m.DisplayName)).ToList();
        var lines = c.Items.Select(x => new PreviewLine(x.Item.Id, x.Item.Name, x.Item.Brand!.Name, x.Qty, x.Item.Price)).ToList();
        return new OrderPreview(c.Hub.Name, c.Price, lines, options, c.VoucherMessage);
    }

    public Order PlaceOrder(Actor actor, OrderRequest req)
    {
        var customer = GetCustomer(actor);
        if (string.IsNullOrWhiteSpace(req.DeliveryAddress))
            throw new BusinessRuleException("A-04", "Please enter a delivery address.");

        var c = Compute(req);                                   // re-checks the hub load (FR15) and recalculates the total
        if (string.IsNullOrWhiteSpace(req.PaymentMethodCode))
            throw new BusinessRuleException("BR13", "Please choose a payment method.");
        var method = _payments.Resolve(req.PaymentMethodCode, customer.CustomerType, c.Price.Total);   // BR13, BR14

        var result = method.Pay(c.Price.Total);
        if (!result.Success) throw new BusinessRuleException("A-11", result.Message);                  // E8: no order is created

        var p = c.Price;
        var order = Order.CreatePlaced(customer.Id, c.Hub.Id, method.Code, p.Total, c.PlacedAt);
        order.DeliveryAddress = req.DeliveryAddress.Trim();
        order.DistanceKm = req.DistanceKm;
        order.VoucherId = c.Voucher?.Id;
        order.Subtotal = p.S; order.QuietDiscount = p.Q; order.VoucherDiscount = p.V;
        order.DeliveryFee = p.D; order.RushSurcharge = p.R; order.RainSurcharge = p.R2;
        order.SnapActiveOrders = c.Load.ActiveOrders; order.SnapCapacity = c.Load.Capacity; order.SnapHeavyRain = c.Rain;
        foreach (var (item, qty) in c.Items)
            order.Lines.Add(new OrderLine { MenuItemId = item.Id, Quantity = qty, UnitPrice = item.Price });
        order.Payment = new Payment { MethodCode = method.Code, Amount = p.Total, Status = result.Status };

        _db.Orders.Add(order);
        try { _db.SaveChanges(); }       // order, lines, snapshot, payment and first history row in one transaction
        catch
        {
            if (result.Status == PaymentStatus.Paid) method.Refund(p.Total);   // E9: nothing stored, so undo the charge
            throw;
        }
        return order;
    }

    private Order LoadOrder(int id) => _db.Orders
        .Include(o => o.Hub).Include(o => o.Customer).Include(o => o.Voucher).Include(o => o.Payment)
        .Include(o => o.Lines).ThenInclude(l => l.MenuItem)
        .Include(o => o.History)
        .AsSplitQuery()
        .FirstOrDefault(o => o.Id == id)
        ?? throw new BusinessRuleException("FR3", "Order not found.");

    /// <summary>FR22: edit items while Placed; the price is recalculated from the stored snapshot (BR17).</summary>
    public Order EditOrder(Actor actor, int orderId, IReadOnlyList<OrderLineRequest> lines, bool removeVoucher = false)
    {
        var customer = GetCustomer(actor);
        var order = LoadOrder(orderId);
        if (order.CustomerId != customer.Id) throw new BusinessRuleException("FR3", "This is not your order.");
        if (order.Status != OrderStatus.Placed)
            throw new BusinessRuleException("BR15", "An order can only be edited while it is Placed.");   // E10

        var hub = _db.Hubs.Include(h => h.HubBrands).Single(h => h.Id == order.HubId);
        var items = ResolveItems(hub, lines);                                      // BR1 / BR12
        var s = items.Sum(x => x.Item.Price * x.Qty);
        var voucher = removeVoucher ? null : order.Voucher;
        var snapshotLoad = new HubLoad(order.SnapActiveOrders, order.SnapCapacity);
        var price = _pricing.Calculate(new PricingInput(s, order.DistanceKm, order.PlacedAt, snapshotLoad,
                                                        order.SnapHeavyRain, voucher?.ToInfo()));   // BR1, BR9 on the new S
        _payments.Resolve(order.PaymentMethodCode, customer.CustomerType, price.Total);              // BR14 again

        order.Lines.Clear();
        foreach (var (item, qty) in items)
            order.Lines.Add(new OrderLine { MenuItemId = item.Id, Quantity = qty, UnitPrice = item.Price });
        order.Voucher = voucher;
        order.VoucherId = voucher?.Id;
        order.Subtotal = price.S; order.QuietDiscount = price.Q; order.VoucherDiscount = price.V;
        order.DeliveryFee = price.D; order.RushSurcharge = price.R; order.RainSurcharge = price.R2;
        order.Total = price.Total;
        if (order.Payment is not null) order.Payment.Amount = price.Total;   // simulated: the payment follows the new total
        _db.SaveChanges();
        return order;
    }

    /// <summary>Cancel by the customer, reject by Kitchen Staff (reason needed) or cancel by Admin. The state machine decides who may.</summary>
    public void CancelOrder(Actor actor, int orderId, string? reason = null)
    {
        var order = LoadOrder(orderId);
        _sm.Transition(order, OrderStatus.Cancelled, actor, _clock.Now, reason);   // BR15, BR16

        if (order.Payment is { Status: PaymentStatus.Paid } payment)
        {
            var method = _payments.Resolve(order.PaymentMethodCode, order.Customer!.CustomerType, order.Total);
            var refund = method.Refund(payment.Amount);                             // FR26: online-paid orders are refunded in full
            payment.Status = refund.Status;
            payment.RefundedAmount = payment.Amount;
        }
        _db.SaveChanges();
    }

    public Order GetOrderFor(Actor actor, int orderId)
    {
        var o = LoadOrder(orderId);
        var allowed = actor.Role switch
        {
            Role.Admin => true,
            Role.Customer => o.CustomerId == actor.UserId,
            Role.KitchenStaff => actor.HubId == o.HubId,
            Role.Shipper => o.AssignedShipperId == actor.UserId,
            _ => false
        };
        if (!allowed) throw new BusinessRuleException("FR3", "You are not allowed to see this order (403).");
        return o;
    }

    public IReadOnlyList<Order> ListForCustomer(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Customer);
        return _db.Orders.Include(o => o.Hub).Where(o => o.CustomerId == actor.UserId).OrderByDescending(o => o.Id).ToList();
    }

    public IReadOnlyList<Order> ListRecent(Actor actor, int take = 50)
    {
        _auth.EnsureRole(actor, Role.Admin);
        return _db.Orders.Include(o => o.Hub).Include(o => o.Customer).OrderByDescending(o => o.Id).Take(take).ToList();
    }
}
