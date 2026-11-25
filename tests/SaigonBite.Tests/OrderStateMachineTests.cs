using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

public class OrderStateMachineTests
{
    private const int CustomerId = 1, HubId = 7, ShipperId = 10;
    private static readonly DateTime At = new(2026, 11, 25, 12, 0, 0);
    private readonly OrderStateMachine _sm = new();

    private static Actor ActorFor(Role role) => role switch
    {
        Role.Customer => new Actor(CustomerId, Role.Customer),
        Role.KitchenStaff => new Actor(2, Role.KitchenStaff, HubId),
        Role.Shipper => new Actor(ShipperId, Role.Shipper, HubId),
        _ => new Actor(99, Role.Admin)
    };

    private static Order OrderIn(OrderStatus status, bool cod = false)
    {
        var o = Order.CreatePlaced(CustomerId, HubId, cod ? PaymentCodes.CashOnDelivery : PaymentCodes.MoMo, 171_000m, At);
        o.Status = status;
        o.AssignedShipperId = ShipperId;
        return o;
    }

    // ---- Invalid transitions S-01 .. S-08  (Test Cases T-44 .. T-51)
    [Theory]
    [InlineData("S-01/T-44", OrderStatus.Placed, OrderStatus.Ready, Role.KitchenStaff)]
    [InlineData("S-02/T-45", OrderStatus.Placed, OrderStatus.Delivered, Role.Shipper)]
    [InlineData("S-03/T-46", OrderStatus.Ready, OrderStatus.Delivered, Role.Shipper)]
    [InlineData("S-04/T-47", OrderStatus.Delivered, OrderStatus.Placed, Role.Admin)]
    [InlineData("S-05/T-48", OrderStatus.Cancelled, OrderStatus.Confirmed, Role.Admin)]
    [InlineData("S-06/T-49", OrderStatus.Failed, OrderStatus.Delivered, Role.Shipper)]
    [InlineData("S-07/T-50", OrderStatus.Preparing, OrderStatus.Cancelled, Role.Customer)]
    [InlineData("S-08/T-51", OrderStatus.Confirmed, OrderStatus.Cancelled, Role.KitchenStaff)]
    public void S01_to_S08_InvalidTransitions_RejectedByBusinessLayer(string id, OrderStatus fromState, OrderStatus to, Role role)
    {
        var order = OrderIn(fromState);
        var historyBefore = order.History.Count;
        AssertRule("BR15", () => _sm.Transition(order, to, ActorFor(role), At, "reason"));
        Assert.Equal(fromState, order.Status);                   // unchanged
        Assert.Equal(historyBefore, order.History.Count);   // no history row written
    }

    // ---- T-52 happy path: 6 history rows (none -> Placed + 5 transitions), NFR5
    [Fact]
    public void T52_HappyPath_To_Delivered_Writes_6_HistoryRows()
    {
        var o = Order.CreatePlaced(CustomerId, HubId, PaymentCodes.MoMo, 171_000m, At);
        o.AssignedShipperId = ShipperId;
        var k = ActorFor(Role.KitchenStaff);
        var s = ActorFor(Role.Shipper);

        _sm.Transition(o, OrderStatus.Confirmed, k, At);
        _sm.Transition(o, OrderStatus.Preparing, k, At);
        _sm.Transition(o, OrderStatus.Ready, k, At);
        _sm.Transition(o, OrderStatus.OutForDelivery, s, At);
        _sm.Transition(o, OrderStatus.Delivered, s, At);

        Assert.Equal(OrderStatus.Delivered, o.Status);
        Assert.Equal(6, o.History.Count);
        Assert.Null(o.History[0].FromStatus);
        Assert.Equal(OrderStatus.Placed, o.History[0].ToStatus);
        Assert.All(o.History.Skip(1), h => Assert.NotNull(h.FromStatus));
    }

    // ---- T-53 kitchen rejection needs a reason (BR16)
    [Fact]
    public void T53_BR16_KitchenRejection_NeedsReason()
    {
        var o = OrderIn(OrderStatus.Placed);
        var k = ActorFor(Role.KitchenStaff);
        AssertRule("BR16", () => _sm.Transition(o, OrderStatus.Cancelled, k, At, "  "));
        _sm.Transition(o, OrderStatus.Cancelled, k, At, "Out of beef");
        Assert.Equal(OrderStatus.Cancelled, o.Status);
    }

    // ---- T-54 allowed cancellations (A-06)
    [Fact] public void T54_Customer_Cancels_Placed() { var o = OrderIn(OrderStatus.Placed); _sm.Transition(o, OrderStatus.Cancelled, ActorFor(Role.Customer), At); Assert.Equal(OrderStatus.Cancelled, o.Status); }
    [Fact] public void T54_Customer_Cancels_Confirmed() { var o = OrderIn(OrderStatus.Confirmed); _sm.Transition(o, OrderStatus.Cancelled, ActorFor(Role.Customer), At); Assert.Equal(OrderStatus.Cancelled, o.Status); }
    [Fact] public void T54_Admin_Cancels_Confirmed() { var o = OrderIn(OrderStatus.Confirmed); _sm.Transition(o, OrderStatus.Cancelled, ActorFor(Role.Admin), At); Assert.Equal(OrderStatus.Cancelled, o.Status); }

    // ---- T-55 failed delivery
    [Fact]
    public void T55_Shipper_Reports_FailedDelivery()
    {
        var o = OrderIn(OrderStatus.OutForDelivery);
        _sm.Transition(o, OrderStatus.Failed, ActorFor(Role.Shipper), At, "Customer unreachable");
        Assert.Equal(OrderStatus.Failed, o.Status);
        Assert.Equal("Customer unreachable", o.History.Last().Reason);
    }

    // ---- extra rule checks
    [Fact] public void FR20_COD_CannotBeDelivered_Until_CashCollected()
    {
        var o = OrderIn(OrderStatus.OutForDelivery, cod: true);
        AssertRule("BR14", () => _sm.Transition(o, OrderStatus.Delivered, ActorFor(Role.Shipper), At));
        o.CashCollected = true;
        _sm.Transition(o, OrderStatus.Delivered, ActorFor(Role.Shipper), At);
        Assert.Equal(OrderStatus.Delivered, o.Status);
    }

    [Fact] public void Kitchen_Of_Another_Hub_Cannot_Confirm()
    {
        var o = OrderIn(OrderStatus.Placed);
        AssertRule("BR15", () => _sm.Transition(o, OrderStatus.Confirmed, new Actor(3, Role.KitchenStaff, HubId + 1), At));
    }

    [Fact] public void Shipper_NotAssigned_Cannot_PickUp()
    {
        var o = OrderIn(OrderStatus.Ready);
        AssertRule("BR15", () => _sm.Transition(o, OrderStatus.OutForDelivery, new Actor(55, Role.Shipper, HubId), At));
    }

    [Fact] public void Other_Customer_Cannot_Cancel()
    {
        var o = OrderIn(OrderStatus.Placed);
        AssertRule("BR15", () => _sm.Transition(o, OrderStatus.Cancelled, new Actor(500, Role.Customer), At));
    }

    [Fact] public void Exactly_Eight_Transitions_Are_Allowed()
    {
        var all = Enum.GetValues<OrderStatus>();
        var count = all.SelectMany(f => all.Select(t => (f, t))).Count(p => _sm.IsAllowedPair(p.f, p.t));
        Assert.Equal(8, count);
    }
}
