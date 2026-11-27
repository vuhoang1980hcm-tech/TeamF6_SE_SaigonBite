using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Data.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>UC1 tests (post-conditions of section 2.2.1).</summary>
public class OrderServiceTests : ServiceTestBase
{
    [Fact]
    public void T61_UC1_PlaceOrder_Success_Postconditions()
    {
        var o = Place(LocalActor);                       // worked example: 150,000, 4.2 km, 12:00, load 0%

        var saved = Db.Orders.Include(x => x.Lines).Include(x => x.Payment).Include(x => x.History).Single(x => x.Id == o.Id);
        Assert.Equal(OrderStatus.Placed, saved.Status);
        Assert.Equal(171_000m, saved.Total);
        Assert.Equal(15_000m, saved.QuietDiscount);
        Assert.Equal(30_000m, saved.DeliveryFee);
        Assert.Equal(6_000m, saved.RushSurcharge);
        Assert.Equal(2, saved.Lines.Count);
        Assert.Contains(saved.Lines, l => l.UnitPrice == 90_000m);
        Assert.Equal(0, saved.SnapActiveOrders);
        Assert.Equal(100, saved.SnapCapacity);
        Assert.False(saved.SnapHeavyRain);
        Assert.Equal(PaymentStatus.Paid, saved.Payment!.Status);
        Assert.Single(saved.History);
        Assert.Null(saved.History[0].FromStatus);
        Assert.Equal(OrderStatus.Placed, saved.History[0].ToStatus);
        Assert.Equal(0, LoadSvc.GetLoad(saved.HubId).ActiveOrders);   // Placed orders do not count yet
    }

    [Fact]
    public void T62_UC1_COD_Payment_Is_Pending()
    {
        var o = Place(LocalActor, StandardRequest(payment: PaymentCodes.CashOnDelivery));
        Assert.Equal(PaymentStatus.Pending, Db.Payments.Single(p => p.OrderId == o.Id).Status);
    }

    [Fact]
    public void T63_UC1_Tourist_Can_Pay_With_PayPal_But_Not_MoMo()
    {
        var o = Place(TouristActor, StandardRequest(payment: PaymentCodes.PayPal));
        Assert.Equal(PaymentCodes.PayPal, o.PaymentMethodCode);
        AssertRule("BR13", () => Place(TouristActor, StandardRequest(payment: PaymentCodes.MoMo)));
        Assert.Equal(1, Db.Orders.Count());
    }

    [Fact]
    public void T64_UC1_E1_SubtotalBelow50000_Refused_NoRows()
    {
        var req = StandardRequest() with { Lines = new[] { new OrderLineRequest(ItemId("Egg banh mi"), 1) } };   // 45,000
        AssertRule("BR1", () => Place(LocalActor, req));
        AssertNothingStored();
    }

    [Theory]
    [InlineData(0)] [InlineData(21)]
    public void T65_UC1_E2_Quantity_Outside_1_to_20_Refused(int qty)
    {
        var req = StandardRequest() with { Lines = new[] { new OrderLineRequest(ItemId("Signature beef pho"), qty) } };
        AssertRule("BR12", () => Place(LocalActor, req));
        AssertNothingStored();
    }

    [Fact]
    public void T66_UC1_E3_Distance_Above_8km_Refused() =>
        AssertRule("BR2", () => Place(LocalActor, StandardRequest(km: 8.01)));

    [Fact]
    public void T67_UC1_E4_FullHub_Refused()
    {
        var phoOnly = new HubService(Db, Auth).Create(Admin, "Tiny hub", "addr", "1", new[] { BrandId("Pho 24") });
        AddOrder(phoOnly, OrderStatus.Confirmed);                  // 1 of 1 = 100% load
        var req = new OrderRequest(phoOnly.Id, new[] { new OrderLineRequest(ItemId("Signature beef pho"), 1) },
                                   "addr", 3m, null, PaymentCodes.MoMo);
        AssertRule("BR8", () => Place(LocalActor, req));
        Assert.Equal(1, Db.Orders.Count());                        // only the seeded Confirmed one
    }

    [Fact]
    public void T68_UC1_E5_Item_Of_Brand_The_Hub_Does_Not_Operate_Refused()
    {
        var phoOnly = new HubService(Db, Auth).Create(Admin, "Pho hub", "addr", "50", new[] { BrandId("Pho 24") });
        var req = new OrderRequest(phoOnly.Id, new[] { new OrderLineRequest(ItemId("Grilled pork banh mi"), 2) },
                                   "addr", 3m, null, PaymentCodes.MoMo);
        AssertRule("BR12", () => Place(LocalActor, req));
    }

    [Fact]
    public void T69_UC1_E7_COD_Above_1000000_Refused()
    {
        var req = StandardRequest(payment: PaymentCodes.CashOnDelivery) with
            { Lines = new[] { new OrderLineRequest(ItemId("Signature beef pho"), 20) } };   // 1,800,000 - 10% = 1,620,000
        AssertRule("BR14", () => Place(LocalActor, req));
        AssertNothingStored();
    }

    [Fact]
    public void T70_UC1_E8_Gateway_Declines_No_Order_Created()
    {
        Gw.ForceDecline = true;
        AssertRule("A-11", () => Place(LocalActor));
        AssertNothingStored();
    }

    [Fact]
    public void T71_UC1_E11_NonCustomer_Role_Refused()
    {
        AssertRule("FR3", () => Orders.PlaceOrder(KitchenOf(D1), StandardRequest()));
        AssertRule("FR3", () => Orders.Preview(Admin, StandardRequest()));
    }

    [Fact]
    public void T72_UC1_Voucher_Applies_To_S_Minus_Q_And_Rounds_Once()
    {
        // S 150,000; Q 15,000; V = 10% of 135,000 = 13,500; D 30,000; R 6,000 => raw 157,500 => 158,000
        var o = Place(LocalActor, StandardRequest(voucher: "saigon10"));
        Assert.Equal(13_500m, o.VoucherDiscount);
        Assert.Equal(158_000m, o.Total);
        Assert.NotNull(o.VoucherId);
    }

    [Fact]
    public void T73_UC1_A1_Invalid_Voucher_Shows_Message_And_Order_Continues_Without_It()
    {
        var unknown = Orders.Preview(LocalActor, StandardRequest(voucher: "NOPE"));
        Assert.NotNull(unknown.VoucherMessage);
        Assert.Equal(171_000m, unknown.Price.Total);

        var tooSmall = StandardRequest(voucher: "SAIGON10") with { Lines = new[] { new OrderLineRequest(ItemId("Grilled pork banh mi"), 1) } };  // S 60,000 < min 100,000
        var p = Orders.Preview(LocalActor, tooSmall);
        Assert.NotNull(p.VoucherMessage);
        Assert.Equal(0m, p.Price.V);
    }

    [Fact]
    public void T74_UC1_Preview_Offers_Only_The_Methods_Of_The_Customer_Group()
    {
        var local = Orders.Preview(LocalActor, StandardRequest()).PaymentOptions.Select(o => o.Code).OrderBy(x => x).ToArray();
        var tourist = Orders.Preview(TouristActor, StandardRequest()).PaymentOptions.Select(o => o.Code).OrderBy(x => x).ToArray();
        Assert.Equal(new[] { "COD", "MOMO", "VNPAY" }, local);
        Assert.Equal(new[] { "APPLEPAY", "COD", "PAYPAL" }, tourist);
    }

    [Fact]
    public void T75_NFR5_Stored_Total_Can_Be_Reproduced_From_The_Snapshot()
    {
        var placed = Place(LocalActor, StandardRequest(voucher: "SAIGON10"));
        var o = Db.Orders.Include(x => x.Lines).Include(x => x.Voucher).Single(x => x.Id == placed.Id);

        var again = new PricingService().Calculate(new PricingInput(
            o.Lines.Sum(l => l.UnitPrice * l.Quantity), o.DistanceKm, o.PlacedAt,
            new HubLoad(o.SnapActiveOrders, o.SnapCapacity), o.SnapHeavyRain, o.Voucher?.ToInfo()));
        Assert.Equal(o.Total, again.Total);
        Assert.Equal(o.QuietDiscount, again.Q);
        Assert.Equal(o.DeliveryFee, again.D);
    }

    [Fact]
    public void T76_FR12_HeavyRain_Flag_Is_Copied_To_The_Order()
    {
        new SettingsService(Db, Auth).SetHeavyRain(Admin, true);
        var o = Place(LocalActor);
        Assert.True(o.SnapHeavyRain);
        Assert.Equal(10_000m, o.RainSurcharge);
        Assert.Equal(181_000m, o.Total);
    }

    // ---------------- Edit (FR22)
    [Fact]
    public void T77_UC1_Edit_While_Placed_Recalculates_From_Snapshot()
    {
        var o = Place(LocalActor);
        // later changes must not matter: rain turns on, menu price changes
        new SettingsService(Db, Auth).SetHeavyRain(Admin, true);
        Db.MenuItems.Single(m => m.Name == "Signature beef pho").Price = 100_000m; Db.SaveChanges();

        var edited = Orders.EditOrder(LocalActor, o.Id, new[] { new OrderLineRequest(ItemId("Signature beef pho"), 2) });  // 2 x 100,000
        Assert.Equal(OrderStatus.Placed, edited.Status);
        Assert.Equal(200_000m, edited.Subtotal);
        Assert.False(edited.SnapHeavyRain);                       // snapshot unchanged
        Assert.Equal(0m, edited.RainSurcharge);                   // no rain surcharge: the snapshot said dry
        Assert.Equal(20_000m, edited.QuietDiscount);              // load 0% from the snapshot
        // 200,000 - 20,000 + 30,000 + 6,000 = 216,000
        Assert.Equal(216_000m, edited.Total);
        Assert.Single(Db.OrderLines.Where(l => l.OrderId == o.Id));
        Assert.Single(Db.OrderStatusHistories.Where(h => h.OrderId == o.Id));
    }

    [Fact]
    public void T78_UC1_Edit_Below_Minimum_Refused_Order_Unchanged()
    {
        var o = Place(LocalActor);
        AssertRule("BR1", () => Orders.EditOrder(LocalActor, o.Id, new[] { new OrderLineRequest(ItemId("Egg banh mi"), 1) }));
        Assert.Equal(171_000m, Db.Orders.AsNoTracking().Single(x => x.Id == o.Id).Total);
    }

    [Fact]
    public void T79_UC1_Edit_Breaking_Voucher_Minimum_Refused_Unless_Voucher_Removed()
    {
        var o = Place(LocalActor, StandardRequest(voucher: "SAIGON10"));
        var small = new[] { new OrderLineRequest(ItemId("Grilled pork banh mi"), 1) };    // 60,000 < voucher minimum 100,000
        AssertRule("BR9", () => Orders.EditOrder(LocalActor, o.Id, small));
        var edited = Orders.EditOrder(LocalActor, o.Id, small, removeVoucher: true);
        Assert.Null(edited.VoucherId);
        Assert.Equal(0m, edited.VoucherDiscount);
    }

    [Fact]
    public void T80_UC1_E10_Edit_After_Confirmed_Refused()
    {
        var o = Place(LocalActor);
        Fulfil.Confirm(KitchenOf(D1), o.Id);
        AssertRule("BR15", () => Orders.EditOrder(LocalActor, o.Id, new[] { new OrderLineRequest(ItemId("Signature beef pho"), 3) }));
    }

    [Fact]
    public void T81_UC1_Edit_Of_Someone_Elses_Order_Refused()
    {
        var o = Place(LocalActor);
        AssertRule("FR3", () => Orders.EditOrder(TouristActor, o.Id, new[] { new OrderLineRequest(ItemId("Signature beef pho"), 1) }));
        AssertRule("FR3", () => Orders.GetOrderFor(TouristActor, o.Id));
    }

    // ---------------- Cancel (FR26, BR16)
    [Fact]
    public void T82_UC1_Customer_Cancels_Placed_Online_Order_Is_Refunded()
    {
        var o = Place(LocalActor);
        Orders.CancelOrder(LocalActor, o.Id);

        var saved = Db.Orders.Include(x => x.Payment).Include(x => x.History).AsNoTracking().Single(x => x.Id == o.Id);
        Assert.Equal(OrderStatus.Cancelled, saved.Status);
        Assert.Equal(PaymentStatus.Refunded, saved.Payment!.Status);
        Assert.Equal(saved.Total, saved.Payment.RefundedAmount);
        Assert.Equal(2, saved.History.Count);
    }

    [Fact]
    public void T83_UC1_Cancel_COD_Order_Has_Nothing_To_Refund()
    {
        var o = Place(LocalActor, StandardRequest(payment: PaymentCodes.CashOnDelivery));
        Orders.CancelOrder(LocalActor, o.Id);
        Assert.Equal(PaymentStatus.Pending, Db.Payments.AsNoTracking().Single(p => p.OrderId == o.Id).Status);
    }

    [Fact]
    public void T84_BR16_Customer_And_Admin_Cancel_Confirmed_But_Nobody_Cancels_Preparing()
    {
        var a = Place(LocalActor); Fulfil.Confirm(KitchenOf(D1), a.Id);
        Orders.CancelOrder(LocalActor, a.Id);
        Assert.Equal(OrderStatus.Cancelled, Db.Orders.AsNoTracking().Single(x => x.Id == a.Id).Status);

        var b = Place(LocalActor); Fulfil.Confirm(KitchenOf(D1), b.Id);
        Orders.CancelOrder(Admin, b.Id);
        Assert.Equal(OrderStatus.Cancelled, Db.Orders.AsNoTracking().Single(x => x.Id == b.Id).Status);

        var c = Place(LocalActor); Fulfil.Confirm(KitchenOf(D1), c.Id); Fulfil.Prepare(KitchenOf(D1), c.Id);
        AssertRule("BR15", () => Orders.CancelOrder(LocalActor, c.Id));
    }

    [Fact]
    public void T85_BR16_Kitchen_Reject_Needs_A_Reason_And_Refunds()
    {
        var o = Place(LocalActor);
        AssertRule("BR16", () => Orders.CancelOrder(KitchenOf(D1), o.Id, " "));
        Orders.CancelOrder(KitchenOf(D1), o.Id, "Out of beef");
        var saved = Db.Orders.Include(x => x.Payment).AsNoTracking().Single(x => x.Id == o.Id);
        Assert.Equal(OrderStatus.Cancelled, saved.Status);
        Assert.Equal(PaymentStatus.Refunded, saved.Payment!.Status);
    }

    [Fact]
    public void T86_Customer_Sees_Only_Own_Orders()
    {
        Place(LocalActor); Place(TouristActor, StandardRequest(payment: PaymentCodes.PayPal));
        Assert.Single(Orders.ListForCustomer(LocalActor));
        Assert.Single(Orders.ListForCustomer(TouristActor));
        Assert.Equal(2, Orders.ListRecent(Admin).Count);
        AssertRule("FR3", () => Orders.ListRecent(LocalActor));
    }

    private void AssertNothingStored()
    {
        Assert.Equal(0, Db.Orders.Count());
        Assert.Equal(0, Db.OrderLines.Count());
        Assert.Equal(0, Db.Payments.Count());
        Assert.Equal(0, Db.OrderStatusHistories.Count());
    }
}
