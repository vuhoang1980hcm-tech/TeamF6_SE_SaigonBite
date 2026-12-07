using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Data.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>UC6 tests: kitchen, shipper assignment (A-01) and delivery.</summary>
public class FulfilmentServiceTests : ServiceTestBase
{
    private Order Reload(int id) => Db.Orders.AsNoTracking().Include(o => o.History).Include(o => o.Payment).Single(o => o.Id == id);

    [Fact]
    public void T87_UC6_Full_Lifecycle_To_Delivered_Writes_6_History_Rows()
    {
        var o = Place(LocalActor);
        var kitchen = KitchenOf(D1); var shipper = ShipperOf(D1);

        Fulfil.Confirm(kitchen, o.Id);
        Assert.Equal(1, LoadSvc.GetLoad(o.HubId).ActiveOrders);      // Confirmed now counts towards the load
        Fulfil.Prepare(kitchen, o.Id);
        Assert.Equal(1, LoadSvc.GetLoad(o.HubId).ActiveOrders);
        Fulfil.MarkReady(kitchen, o.Id);
        Assert.Equal(0, LoadSvc.GetLoad(o.HubId).ActiveOrders);      // Ready no longer counts

        Assert.Equal(shipper.UserId, Reload(o.Id).AssignedShipperId);   // auto-assigned (A-01)
        Fulfil.PickUp(shipper, o.Id);
        Fulfil.MarkDelivered(shipper, o.Id, cashCollected: false);

        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.Delivered, saved.Status);
        Assert.Equal(6, saved.History.Count);
    }

    [Fact]
    public void T88_UC6_Kitchen_Of_Another_Hub_Cannot_Act()
    {
        var o = Place(LocalActor);
        AssertRule("BR15", () => Fulfil.Confirm(KitchenOf("Hub Thu Duc"), o.Id));
        AssertRule("FR3", () => Fulfil.KitchenQueue(LocalActor));
    }

    [Fact]
    public void T89_UC6_Kitchen_Queue_Shows_Only_Open_Orders_Of_Own_Hub()
    {
        var a = Place(LocalActor);
        Place(LocalActor, StandardRequest("Hub Thu Duc"));
        var cancelled = Place(LocalActor); Orders.CancelOrder(LocalActor, cancelled.Id);

        var q = Fulfil.KitchenQueue(KitchenOf(D1));
        Assert.Equal(D1, q.Hub.Name);
        Assert.Equal(a.Id, Assert.Single(q.Orders).Id);
    }

    [Fact]
    public void T90_A01_Auto_Assign_Picks_The_Shipper_With_Fewest_Active_Deliveries()
    {
        var hub = HubByName(D1);
        Accounts.CreateStaff(Admin, Role.Shipper, "Second shipper", "shipper_b", "Password1!", hub.Id);
        var kitchen = KitchenOf(D1);

        var first = Place(LocalActor); Fulfil.Confirm(kitchen, first.Id); Fulfil.Prepare(kitchen, first.Id); Fulfil.MarkReady(kitchen, first.Id);
        var second = Place(LocalActor); Fulfil.Confirm(kitchen, second.Id); Fulfil.Prepare(kitchen, second.Id); Fulfil.MarkReady(kitchen, second.Id);

        Assert.NotEqual(Reload(first.Id).AssignedShipperId, Reload(second.Id).AssignedShipperId);
    }

    [Fact]
    public void T91_A01_Shipper_Can_Only_Pick_Up_Own_Orders_And_Admin_Can_Reassign()
    {
        var o = Place(LocalActor);
        var kitchen = KitchenOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id);

        var hub = HubByName(D1);
        var other = Accounts.CreateStaff(Admin, Role.Shipper, "Other", "other_shipper", "Password1!", hub.Id);
        Fulfil.AssignShipper(Admin, o.Id, other.Id);

        AssertRule("BR15", () => Fulfil.PickUp(ShipperOf(D1), o.Id));                       // the first shipper is no longer assigned
        Fulfil.PickUp(new Actor(other.Id, Role.Shipper, hub.Id), o.Id);
        Assert.Equal(OrderStatus.OutForDelivery, Reload(o.Id).Status);
    }

    [Fact]
    public void T92_FR20_COD_Needs_Cash_Confirmed_Before_Delivered()
    {
        var o = Place(LocalActor, StandardRequest(payment: PaymentCodes.CashOnDelivery));
        var kitchen = KitchenOf(D1); var shipper = ShipperOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id); Fulfil.PickUp(shipper, o.Id);

        AssertRule("BR14", () => Fulfil.MarkDelivered(shipper, o.Id, cashCollected: false));
        Assert.False(Reload(o.Id).CashCollected);
        Assert.Equal(OrderStatus.OutForDelivery, Reload(o.Id).Status);

        Fulfil.MarkDelivered(shipper, o.Id, cashCollected: true);
        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.Delivered, saved.Status);
        Assert.True(saved.CashCollected);
    }

    [Fact]
    public void T93_A02_Failed_Delivery_Stores_Reason_And_Refunds_Online_Payment()
    {
        var o = Place(LocalActor);
        var kitchen = KitchenOf(D1); var shipper = ShipperOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id); Fulfil.PickUp(shipper, o.Id);

        AssertRule("BR15", () => Fulfil.ReportFailed(shipper, o.Id, ""));
        Fulfil.ReportFailed(shipper, o.Id, "Customer unreachable");

        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.Failed, saved.Status);
        Assert.Equal("Customer unreachable", saved.History.Last().Reason);
        Assert.Equal(PaymentStatus.Refunded, saved.Payment!.Status);   // A-02 revised: refunded in full
        Assert.Equal(saved.Payment.Amount, saved.Payment.RefundedAmount);
    }

    [Fact]
    public void T94_UC6_Shipper_Board_Shows_Active_And_History()
    {
        var o = Place(LocalActor);
        var kitchen = KitchenOf(D1); var shipper = ShipperOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id);

        var board = Fulfil.ShipperBoard(shipper);
        Assert.Single(board.Active);
        Assert.Empty(board.History);

        Fulfil.PickUp(shipper, o.Id); Fulfil.MarkDelivered(shipper, o.Id, false);
        board = Fulfil.ShipperBoard(shipper);
        Assert.Empty(board.Active);
        Assert.Single(board.History);
        AssertRule("FR3", () => Fulfil.ShipperBoard(LocalActor));
    }

    [Fact]
    public void T95_Admin_Assign_Only_While_Ready_And_Only_Shipper_Of_The_Hub()
    {
        var o = Place(LocalActor);
        var otherHubShipper = ShipperOf("Hub Thu Duc");
        AssertRule("BR15", () => Fulfil.AssignShipper(Admin, o.Id, otherHubShipper.UserId));     // not Ready yet

        var kitchen = KitchenOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id);
        AssertRule("A-01", () => Fulfil.AssignShipper(Admin, o.Id, otherHubShipper.UserId));    // wrong hub
        AssertRule("FR3", () => Fulfil.AssignShipper(LocalActor, o.Id, ShipperOf(D1).UserId));
    }
}
