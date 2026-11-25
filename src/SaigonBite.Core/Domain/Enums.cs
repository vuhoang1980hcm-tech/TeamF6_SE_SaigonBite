namespace SaigonBite.Core.Domain;

public enum OrderStatus { Placed, Confirmed, Preparing, Ready, OutForDelivery, Delivered, Cancelled, Failed }
public enum Role { Customer, KitchenStaff, Shipper, Admin }
public enum CustomerType { Local, Tourist }
public enum VoucherType { Percent, Fixed }
public enum PaymentStatus { Pending, Paid, Failed, Refunded, NotApplicable }

/// <summary>The person performing an action. HubId is set for Kitchen Staff.</summary>
public sealed record Actor(int UserId, Role Role, int? HubId = null);
