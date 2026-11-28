using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Data.Services;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>R1 Revenue and R2 Hub Utilization (FR27, FR28). Test IDs T-120 and up.</summary>
public class ReportServiceTests : ServiceTestBase
{
    private ReportService Reports => new(Db, Auth, LoadSvc);
    private static readonly DateTime Today = new(2026, 11, 25);
    private static readonly DateTime Noon = Today.AddHours(12);

    private Order PlaceAtNoon(OrderRequest? req = null) { Clock.Now = Noon; return Place(LocalActor, req); }

    private void ToReady(Order o, DateTime confirmedAt, int prepMinutes)
    {
        var k = KitchenOf(D1);
        Clock.Now = confirmedAt; Fulfil.Confirm(k, o.Id);
        Clock.Now = confirmedAt.AddMinutes(1); Fulfil.Prepare(k, o.Id);
        Clock.Now = confirmedAt.AddMinutes(prepMinutes); Fulfil.MarkReady(k, o.Id);
    }

    private void Deliver(Order o)
    {
        ToReady(o, Noon.AddMinutes(5), 20);
        var s = ShipperOf(D1);
        Fulfil.PickUp(s, o.Id); Fulfil.MarkDelivered(s, o.Id, false);
    }

    [Fact]
    public void T120_R1_Cancelled_And_Failed_Orders_Are_Excluded()
    {
        var delivered = PlaceAtNoon(); Deliver(delivered);
        var stillPlaced = PlaceAtNoon();
        var cancelled = PlaceAtNoon(); Orders.CancelOrder(LocalActor, cancelled.Id);
        var failed = PlaceAtNoon();
        ToReady(failed, Noon.AddMinutes(5), 20);
        Fulfil.PickUp(ShipperOf(D1), failed.Id); Fulfil.ReportFailed(ShipperOf(D1), failed.Id, "Customer unreachable");

        var r = Reports.Revenue(Admin, Today, Today);

        Assert.Equal(2, r.OrderCount);                 // delivered + still Placed
        Assert.Equal(delivered.Total + stillPlaced.Total, r.GrandTotal);
    }

    [Fact]
    public void T121_R1_Category_Split_Adds_Up_To_The_Net_Food_Amount()
    {
        PlaceAtNoon();                                  // 90,000 pho + 60,000 banh mi, Q = 15,000

        var r = Reports.Revenue(Admin, Today, Today);

        Assert.Equal(135_000m, r.FoodNet);
        Assert.Equal(81_000m, r.ByCategory.Single(c => c.Label == "Vietnamese noodles").Amount);   // 135,000 x 90/150
        Assert.Equal(54_000m, r.ByCategory.Single(c => c.Label == "Sandwiches").Amount);           // 135,000 x 60/150
        Assert.Equal(r.FoodNet, r.ByCategory.Sum(c => c.Amount));
    }

    [Fact]
    public void T122_R1_Voucher_Reduces_The_Net_Food_Amount_And_Split_Still_Adds_Up()
    {
        var o = PlaceAtNoon(StandardRequest(voucher: "SAIGON10"));
        var net = o.Subtotal - o.QuietDiscount - o.VoucherDiscount;
        Assert.True(o.VoucherDiscount > 0);

        var r = Reports.Revenue(Admin, Today, Today);

        Assert.Equal(net, r.FoodNet);
        Assert.Equal(net, r.ByCategory.Sum(c => c.Amount));
    }

    [Fact]
    public void T123_R1_Payment_Rows_Fee_Rows_And_Rounding_Reconcile_To_The_Grand_Total()
    {
        var a = PlaceAtNoon();                                                              // MoMo
        var b = PlaceAtNoon(StandardRequest(payment: PaymentCodes.CashOnDelivery));         // COD
        var c = PlaceAtNoon(StandardRequest(voucher: "SAIGON10"));                          // total is rounded to 1,000

        var r = Reports.Revenue(Admin, Today, Today);

        Assert.Equal(a.Total + c.Total, r.ByPayment.Single(p => p.Label == PaymentCodes.MoMo).Amount);
        Assert.Equal(b.Total, r.ByPayment.Single(p => p.Label == PaymentCodes.CashOnDelivery).Amount);
        Assert.Equal(a.DeliveryFee + b.DeliveryFee + c.DeliveryFee, r.DeliveryFees);
        Assert.Equal(a.RushSurcharge + b.RushSurcharge + c.RushSurcharge, r.RushSurcharges);
        Assert.Equal(0m, r.RainSurcharges);
        Assert.Equal(a.Total + b.Total + c.Total, r.GrandTotal);
        Assert.True(Math.Abs(r.Rounding) <= 500m);
        Assert.Equal(r.GrandTotal, r.FoodNet + r.DeliveryFees + r.RushSurcharges + r.RainSurcharges + r.Rounding);
    }

    [Fact]
    public void T124_R1_Only_Orders_Inside_The_Date_Range_Are_Counted()
    {
        PlaceAtNoon();

        Assert.Equal(1, Reports.Revenue(Admin, Today, Today).OrderCount);                   // end date is inclusive
        var other = Reports.Revenue(Admin, Today.AddDays(1), Today.AddDays(1));
        Assert.Equal(0, other.OrderCount);
        Assert.Equal(0m, other.GrandTotal);
        Assert.Empty(other.ByCategory);
    }

    [Fact]
    public void T125_R2_Average_Preparation_Time_Uses_Only_Orders_That_Reached_Ready()
    {
        var a = PlaceAtNoon(); var b = PlaceAtNoon(); var c = PlaceAtNoon(); PlaceAtNoon();
        ToReady(a, Noon.AddMinutes(5), 30);             // 30 min
        ToReady(b, Noon.AddMinutes(10), 10);            // 10 min
        Clock.Now = Noon.AddMinutes(15); Fulfil.Confirm(KitchenOf(D1), c.Id);   // confirmed, never Ready: not in the average

        var row = Reports.Utilization(Admin, Today, Today).Hubs.Single(h => h.HubName == D1);

        Assert.Equal(20.0, row.AvgPrepMinutes!.Value);          // (30 + 10) / 2
        Assert.Equal(3, row.OrdersHandled);              // the 4th order is only Placed
    }

    [Fact]
    public void T126_R2_Hub_Without_Orders_Has_No_Average_And_Zero_Counts()
    {
        PlaceAtNoon();

        var quiet = Reports.Utilization(Admin, Today, Today).Hubs.Single(h => h.HubName == "Hub Thu Duc");

        Assert.Null(quiet.AvgPrepMinutes);
        Assert.Equal(0, quiet.OrdersHandled);
        Assert.Equal(0, quiet.QuietKitchenCount);
        Assert.Equal(3, Reports.Utilization(Admin, Today, Today).Hubs.Count);
    }

    [Fact]
    public void T127_R2_Quiet_Kitchen_Count_Is_The_Number_Of_Orders_With_Q_Above_Zero()
    {
        var a = PlaceAtNoon(); var b = PlaceAtNoon();
        Assert.True(a.QuietDiscount > 0 && b.QuietDiscount > 0);
        b.QuietDiscount = 0; Db.SaveChanges();           // simulate an order placed while the hub was busy

        var row = Reports.Utilization(Admin, Today, Today).Hubs.Single(h => h.HubName == D1);

        Assert.Equal(1, row.QuietKitchenCount);
    }

    [Fact]
    public void T128_R2_Current_Load_Comes_From_HubLoadService()
    {
        var o = PlaceAtNoon();
        Fulfil.Confirm(KitchenOf(D1), o.Id);              // Confirmed counts towards the load (1 of 100)
        var hubId = HubByName(D1).Id;

        var row = Reports.Utilization(Admin, Today, Today).Hubs.Single(h => h.HubId == hubId);

        Assert.Equal(LoadSvc.GetLoad(hubId).Percent, row.CurrentLoadPercent);
        Assert.Equal(1.0m, row.CurrentLoadPercent);
    }

    [Fact]
    public void T129_Reports_Are_Admin_Only_And_Refuse_A_Backwards_Date_Range()
    {
        AssertRule("FR3", () => Reports.Revenue(LocalActor, Today, Today));
        AssertRule("FR3", () => Reports.Utilization(KitchenOf(D1), Today, Today));
        AssertRule("FR27", () => Reports.Revenue(Admin, Today.AddDays(1), Today));
        AssertRule("FR27", () => Reports.Utilization(Admin, Today.AddDays(1), Today));
    }
}
