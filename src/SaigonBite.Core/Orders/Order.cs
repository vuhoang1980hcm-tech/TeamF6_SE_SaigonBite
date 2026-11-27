namespace SaigonBite.Core.Orders;

using SaigonBite.Core.Domain;
using SaigonBite.Core.Payments;

public class OrderStatusHistory
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public OrderStatus? FromStatus { get; set; }
    public OrderStatus ToStatus { get; set; }
    public int ActorId { get; set; }
    public Role ActorRole { get; set; }
    public DateTime At { get; set; }
    public string? Reason { get; set; }
}

/// <summary>Aggregate root (CRC). Status changes only through OrderStateMachine (BR15).</summary>
public class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int HubId { get; set; }
    public Hub? Hub { get; set; }
    public int? VoucherId { get; set; }
    public Voucher? Voucher { get; set; }

    public OrderStatus Status { get; internal set; } = OrderStatus.Placed;
    public string PaymentMethodCode { get; set; } = "";
    public string DeliveryAddress { get; set; } = "";
    public decimal DistanceKm { get; set; }

    // Price breakdown (FR21): every component is stored so the total can be reproduced.
    public decimal Subtotal { get; set; }
    public decimal QuietDiscount { get; set; }
    public decimal VoucherDiscount { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal RushSurcharge { get; set; }
    public decimal RainSurcharge { get; set; }
    public decimal Total { get; set; }

    // Snapshot (BR17): time, hub load and rain flag at placement.
    public DateTime PlacedAt { get; set; }
    public int SnapActiveOrders { get; set; }
    public int SnapCapacity { get; set; }
    public bool SnapHeavyRain { get; set; }

    public int? AssignedShipperId { get; set; }
    public bool CashCollected { get; set; }

    public List<OrderLine> Lines { get; set; } = new();
    public Payment? Payment { get; set; }
    public List<OrderStatusHistory> History { get; set; } = new();

    public bool IsCashOnDelivery => PaymentMethodCode == PaymentCodes.CashOnDelivery;
    public string Number => $"SB{1000 + Id}";

    public static Order CreatePlaced(int customerId, int hubId, string methodCode, decimal total, DateTime placedAt)
    {
        var o = new Order { CustomerId = customerId, HubId = hubId, PaymentMethodCode = methodCode, Total = total, PlacedAt = placedAt };
        o.History.Add(new OrderStatusHistory { FromStatus = null, ToStatus = OrderStatus.Placed, ActorId = customerId, ActorRole = Role.Customer, At = placedAt });
        return o;
    }
}
