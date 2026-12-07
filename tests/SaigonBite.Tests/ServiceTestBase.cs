using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;

namespace SaigonBite.Tests;

public sealed class FakeClock : IClock
{
    public DateTime Now { get; set; } = new DateTime(2026, 11, 25, 12, 0, 0);   // lunch rush
}

/// <summary>Wires the real services to the in-memory database, with a fixed clock and a mock gateway.</summary>
public abstract class ServiceTestBase : DbTestBase
{
    protected readonly FakeClock Clock = new();
    protected readonly MockPaymentGateway Gw = new();
    protected readonly PaymentMethodRegistry Registry;
    protected readonly OrderStateMachine Sm = new();
    protected readonly OrderService Orders;
    protected readonly FulfilmentService Fulfil;
    protected readonly AccountService Accounts;
    protected readonly HubLoadService LoadSvc;

    protected ServiceTestBase()
    {
        Registry = new PaymentMethodRegistry(new IPaymentMethod[]
        {
            new MoMoPayment(Gw), new VnPayPayment(Gw), new ApplePayPayment(Gw), new PayPalPayment(Gw), new CashOnDeliveryPayment()
        });
        LoadSvc = new HubLoadService(Db);
        var settings = new SettingsService(Db, Auth);
        Orders = new OrderService(Db, new PricingService(), LoadSvc, settings, Registry, Sm, Clock, Auth);
        Fulfil = new FulfilmentService(Db, Sm, Clock, Auth, LoadSvc, Registry);
        Accounts = new AccountService(Db, Auth);
    }

    protected Actor LocalActor => new(Db.Users.OfType<LocalCustomer>().First().Id, Role.Customer);
    protected Actor TouristActor => new(Db.Users.OfType<ForeignTourist>().First().Id, Role.Customer);
    protected Actor KitchenOf(string hubName)
    {
        var hub = HubByName(hubName);
        var k = Db.Users.OfType<KitchenStaff>().Where(x => x.HubId == hub.Id).OrderBy(x => x.Id).First();
        return new Actor(k.Id, Role.KitchenStaff, hub.Id);
    }
    protected Actor ShipperOf(string hubName)
    {
        var hub = HubByName(hubName);
        var s = Db.Users.OfType<Shipper>().Where(x => x.HubId == hub.Id).OrderBy(x => x.Id).First();
        return new Actor(s.Id, Role.Shipper, hub.Id);
    }

    protected int ItemId(string name) => Db.MenuItems.Single(m => m.Name == name).Id;
    protected const string D1 = "Hub District 1";

    /// <summary>1 beef pho (90,000) + 1 pork banh mi (60,000): S = 150,000.</summary>
    protected OrderRequest StandardRequest(string hub = D1, string payment = PaymentCodes.MoMo, double km = 4.2, string? voucher = null) =>
        new(HubByName(hub).Id,
            new[] { new OrderLineRequest(ItemId("Signature beef pho"), 1), new OrderLineRequest(ItemId("Grilled pork banh mi"), 1) },
            "12 Nguyen Hue, District 1", (decimal)km, voucher, payment);

    protected Order Place(Actor customer, OrderRequest? req = null) => Orders.PlaceOrder(customer, req ?? StandardRequest());
}
