using Microsoft.AspNetCore.Mvc.ModelBinding;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Data.Services;

namespace SaigonBite.Web.Models;

public static class Ui
{
    public static string StatusText(OrderStatus s) => s == OrderStatus.OutForDelivery ? "Out for Delivery" : s.ToString();

    public static string StatusClass(OrderStatus s) => s switch
    {
        OrderStatus.Cancelled or OrderStatus.Failed => "sb-badge-full",
        OrderStatus.Delivered => "sb-badge-quiet",
        _ => "sb-badge-normal"
    };

    public static string Method(string code) => code switch
    {
        PaymentCodes.MoMo => "MoMo",
        PaymentCodes.VnPay => "VNPay",
        PaymentCodes.ApplePay => "Apple Pay",
        PaymentCodes.PayPal => "PayPal",
        PaymentCodes.CashOnDelivery => "Cash on Delivery",
        _ => code
    };
}

public class CheckoutViewModel
{
    public int HubId { get; set; }
    public Dictionary<int, int> Qty { get; set; } = new();
    public string? Address { get; set; }
    public decimal DistanceKm { get; set; } = 3.0m;
    public string? VoucherCode { get; set; }
    public string? PaymentMethod { get; set; }
    [BindNever] public OrderPreview? Preview { get; set; }
    [BindNever] public string? Error { get; set; }
}

public class EditOrderViewModel
{
    public Order Order { get; set; } = null!;
    public IReadOnlyList<MenuEntry> Menu { get; set; } = new List<MenuEntry>();
    public Dictionary<int, int> Qty { get; set; } = new();
}

public class LocalRegisterForm
{
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? Password { get; set; }
    public string? Code { get; set; }
}

public class TouristRegisterForm
{
    public string? FullName { get; set; }
    public string? Passport { get; set; }
    public string? Nationality { get; set; }
    public string? Email { get; set; }
    public string? Hotel { get; set; }
    public string? Room { get; set; }
    public string? Password { get; set; }
    public string? Code { get; set; }
}

public class RegisterPageModel
{
    public LocalRegisterForm Local { get; set; } = new();
    public TouristRegisterForm Tourist { get; set; } = new();
    public string Tab { get; set; } = "local";
}

public class UserForm
{
    public int? Id { get; set; }
    public string? Role { get; set; }
    public string? FullName { get; set; }
    public string? Identifier { get; set; }
    public string? Password { get; set; }
    public int? HubId { get; set; }
}

public class UsersPageModel
{
    public IReadOnlyList<UserRow> Users { get; set; } = new List<UserRow>();
    public IReadOnlyList<HubSummary> Hubs { get; set; } = new List<HubSummary>();
    public UserForm Form { get; set; } = new();
}

public class BrandForm { public int? Id { get; set; } public string? Name { get; set; } public string? Category { get; set; } }
public class ItemForm { public int? Id { get; set; } public int BrandId { get; set; } public string? Name { get; set; } public string? Description { get; set; } public string? Price { get; set; } }

public class MenuPageModel
{
    public IReadOnlyList<MenuAdminBrand> Brands { get; set; } = new List<MenuAdminBrand>();
    public BrandForm BrandForm { get; set; } = new();
    public ItemForm ItemForm { get; set; } = new();
}

public class VoucherForm
{
    public int? Id { get; set; }
    public string? Code { get; set; }
    public VoucherType Type { get; set; } = VoucherType.Percent;
    public decimal Value { get; set; }
    public decimal? MaxDiscount { get; set; }
    public decimal MinSubtotal { get; set; }
    public DateTime ValidFrom { get; set; } = DateTime.Today;
    public DateTime ValidTo { get; set; } = DateTime.Today.AddDays(30);
}

public class VouchersPageModel
{
    public IReadOnlyList<Voucher> Vouchers { get; set; } = new List<Voucher>();
    public VoucherForm Form { get; set; } = new();
}

public class AdminOrdersModel
{
    public IReadOnlyList<Order> Orders { get; set; } = new List<Order>();
    public IReadOnlyList<ShipperOption> Shippers { get; set; } = new List<ShipperOption>();
}

public class RevenueViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public RevenueReport? Report { get; set; }
}

public class UtilizationViewModel
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public UtilizationReport? Report { get; set; }
}
