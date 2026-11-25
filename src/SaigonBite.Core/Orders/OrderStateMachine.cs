namespace SaigonBite.Core.Orders;

using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;
using S = SaigonBite.Core.Domain.OrderStatus;

/// <summary>Table 2.2 of the design report. Every other pair of states is refused (BR15, FR23).</summary>
public sealed class OrderStateMachine
{
    private static readonly HashSet<(S From, S To)> Allowed = new()
    {
        (S.Placed, S.Confirmed), (S.Placed, S.Cancelled),
        (S.Confirmed, S.Preparing), (S.Confirmed, S.Cancelled),
        (S.Preparing, S.Ready),
        (S.Ready, S.OutForDelivery),
        (S.OutForDelivery, S.Delivered), (S.OutForDelivery, S.Failed),
    };

    public bool IsAllowedPair(S fromState, S to) => Allowed.Contains((fromState, to));

    public void Transition(Order order, S to, Actor actor, DateTime at, string? reason = null)
    {
        var fromState = order.Status;
        if (!IsAllowedPair(fromState, to))
            throw new BusinessRuleException("BR15", $"Transition {fromState} to {to} is not allowed.");

        CheckActorAndConditions(order, fromState, to, actor, reason);

        order.Status = to;
        order.History.Add(new OrderStatusHistory
        {
            OrderId = order.Id, FromStatus = fromState, ToStatus = to,
            ActorId = actor.UserId, ActorRole = actor.Role, At = at, Reason = reason
        });
    }

    private static bool IsKitchenOfHub(Order o, Actor a) => a.Role == Role.KitchenStaff && a.HubId == o.HubId;
    private static bool IsOwner(Order o, Actor a) => a.Role == Role.Customer && a.UserId == o.CustomerId;
    private static bool IsAssignedShipper(Order o, Actor a) => a.Role == Role.Shipper && o.AssignedShipperId == a.UserId;

    private static void CheckActorAndConditions(Order o, S fromState, S to, Actor a, string? reason)
    {
        bool ok = (fromState, to) switch
        {
            (S.Placed, S.Confirmed) => IsKitchenOfHub(o, a),
            (S.Placed, S.Cancelled) => IsOwner(o, a) || IsKitchenOfHub(o, a),
            (S.Confirmed, S.Preparing) => IsKitchenOfHub(o, a),
            (S.Confirmed, S.Cancelled) => IsOwner(o, a) || a.Role == Role.Admin,
            (S.Preparing, S.Ready) => IsKitchenOfHub(o, a),
            (S.Ready, S.OutForDelivery) => IsAssignedShipper(o, a),
            (S.OutForDelivery, S.Delivered) => IsAssignedShipper(o, a),
            (S.OutForDelivery, S.Failed) => IsAssignedShipper(o, a),
            _ => false
        };
        if (!ok)
            throw new BusinessRuleException("BR15", $"{a.Role} may not change an order from {fromState} to {to}.");

        // BR16 / A-06: Kitchen Staff rejection needs a reason.
        if (fromState == S.Placed && to == S.Cancelled && a.Role == Role.KitchenStaff && string.IsNullOrWhiteSpace(reason))
            throw new BusinessRuleException("BR16", "A reason is mandatory when the kitchen rejects an order.");

        // FR20 / BR14: COD needs cash confirmation before Delivered.
        if (to == S.Delivered && o.IsCashOnDelivery && !o.CashCollected)
            throw new BusinessRuleException("BR14", "Cash collection must be confirmed before a COD order is Delivered.");

        // A-02: failed delivery stores a reason.
        if (to == S.Failed && string.IsNullOrWhiteSpace(reason))
            throw new BusinessRuleException("BR15", "A reason is required for a failed delivery.");
    }
}
