namespace SaigonBite.Core.Domain;

using SaigonBite.Core.Orders;
using SaigonBite.Core.Pricing;

/// <summary>Table-per-hierarchy (one Users table, discriminator UserType) so Orders.CustomerId is one FK for both groups.</summary>
public abstract class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    /// <summary>Unique login id: phone number, passport number or staff username.</summary>
    public string Identifier { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public abstract Role Role { get; }
}

public abstract class Customer : User
{
    public string? DefaultAddress { get; set; }
    public override Role Role => Role.Customer;
    public abstract CustomerType CustomerType { get; }
}

public class LocalCustomer : Customer
{
    public string PhoneNumber { get; set; } = "";
    public override CustomerType CustomerType => CustomerType.Local;
}

public class ForeignTourist : Customer
{
    public string PassportNumber { get; set; } = "";
    public string Nationality { get; set; } = "";
    public string Email { get; set; } = "";
    public string? HotelName { get; set; }
    public string? RoomNumber { get; set; }
    public override CustomerType CustomerType => CustomerType.Tourist;
}

public abstract class HubStaff : User
{
    public int? HubId { get; set; }
    public Hub? Hub { get; set; }
}

public class KitchenStaff : HubStaff { public override Role Role => Role.KitchenStaff; }
public class Shipper : HubStaff { public override Role Role => Role.Shipper; }
public class Admin : User { public override Role Role => Role.Admin; }

public class Hub
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Address { get; set; } = "";
    public int KitchenCapacity { get; set; }
    public bool IsActive { get; set; } = true;
    public List<HubBrand> HubBrands { get; set; } = new();
}

public class Brand
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public List<MenuItem> MenuItems { get; set; } = new();
}

public class HubBrand
{
    public int HubId { get; set; }
    public Hub? Hub { get; set; }
    public int BrandId { get; set; }
    public Brand? Brand { get; set; }
}

public class MenuItem
{
    public int Id { get; set; }
    public int BrandId { get; set; }
    public Brand? Brand { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsActive { get; set; } = true;
}

public class Voucher
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public VoucherType Type { get; set; }
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTime ValidFrom { get; set; }
    public DateTime ValidTo { get; set; }
    public bool IsActive { get; set; } = true;

    public VoucherInfo ToInfo() => new(Code, Type, Value, MaxDiscount, MinSubtotal, ValidFrom, ValidTo, IsActive);
}

public class OrderLine
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int MenuItemId { get; set; }
    public MenuItem? MenuItem { get; set; }
    public int Quantity { get; set; }
    /// <summary>Copy of the menu price at order time (BR17).</summary>
    public decimal UnitPrice { get; set; }
    public decimal LineSubtotal => UnitPrice * Quantity;
}

public class Payment
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public string MethodCode { get; set; } = "";
    public decimal Amount { get; set; }
    public PaymentStatus Status { get; set; }
    public decimal RefundedAmount { get; set; }
}

public class SystemSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public const string HeavyRainKey = "HeavyRain";
}
