namespace SaigonBite.Core.Payments;

using SaigonBite.Core.Domain;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;

public static class PaymentCodes
{
    public const string MoMo = "MOMO";
    public const string VnPay = "VNPAY";
    public const string ApplePay = "APPLEPAY";
    public const string PayPal = "PAYPAL";
    public const string CashOnDelivery = "COD";
}

public sealed record PaymentResult(bool Success, PaymentStatus Status, string Message);

/// <summary>Simulated gateway (A-11). Tests set ForceDecline to test E8.</summary>
public interface IPaymentGateway
{
    PaymentResult Charge(string methodCode, decimal amount);
    PaymentResult Refund(string methodCode, decimal amount);
}

public sealed class MockPaymentGateway : IPaymentGateway
{
    public bool ForceDecline { get; set; }
    public PaymentResult Charge(string methodCode, decimal amount) =>
        ForceDecline || amount <= 0
            ? new PaymentResult(false, PaymentStatus.Failed, "Payment declined by the gateway.")
            : new PaymentResult(true, PaymentStatus.Paid, "Approved.");
    public PaymentResult Refund(string methodCode, decimal amount) =>
        new(true, PaymentStatus.Refunded, "Refunded in full (simulated).");
}

/// <summary>Strategy interface (FR19, NFR2). A new method = one new class + one DI registration line.</summary>
public interface IPaymentMethod
{
    string Code { get; }
    string DisplayName { get; }
    bool IsAvailableFor(CustomerType type);
    bool IsAllowedForTotal(decimal total);
    PaymentResult Pay(decimal amount);
    PaymentResult Refund(decimal amount);
}

public abstract class OnlinePaymentMethod : IPaymentMethod
{
    private readonly IPaymentGateway _gateway;
    protected OnlinePaymentMethod(IPaymentGateway gateway) => _gateway = gateway;
    public abstract string Code { get; }
    public abstract string DisplayName { get; }
    public abstract bool IsAvailableFor(CustomerType type);
    public bool IsAllowedForTotal(decimal total) => true;
    public PaymentResult Pay(decimal amount) => _gateway.Charge(Code, amount);
    public PaymentResult Refund(decimal amount) => _gateway.Refund(Code, amount);
}

public sealed class MoMoPayment : OnlinePaymentMethod
{
    public MoMoPayment(IPaymentGateway g) : base(g) { }
    public override string Code => PaymentCodes.MoMo;
    public override string DisplayName => "MoMo";
    public override bool IsAvailableFor(CustomerType type) => type == CustomerType.Local;
}

public sealed class VnPayPayment : OnlinePaymentMethod
{
    public VnPayPayment(IPaymentGateway g) : base(g) { }
    public override string Code => PaymentCodes.VnPay;
    public override string DisplayName => "VNPay";
    public override bool IsAvailableFor(CustomerType type) => type == CustomerType.Local;
}

public sealed class ApplePayPayment : OnlinePaymentMethod
{
    public ApplePayPayment(IPaymentGateway g) : base(g) { }
    public override string Code => PaymentCodes.ApplePay;
    public override string DisplayName => "Apple Pay";
    public override bool IsAvailableFor(CustomerType type) => type == CustomerType.Tourist;
}

public sealed class PayPalPayment : OnlinePaymentMethod
{
    public PayPalPayment(IPaymentGateway g) : base(g) { }
    public override string Code => PaymentCodes.PayPal;
    public override string DisplayName => "PayPal";
    public override bool IsAvailableFor(CustomerType type) => type == CustomerType.Tourist;
}

/// <summary>COD is collected at delivery (A-11); the BR14 limit is part of the contract (Liskov).</summary>
public sealed class CashOnDeliveryPayment : IPaymentMethod
{
    public string Code => PaymentCodes.CashOnDelivery;
    public string DisplayName => "Cash on Delivery";
    public bool IsAvailableFor(CustomerType type) => true;
    public bool IsAllowedForTotal(decimal total) => total <= PricingRules.CodLimit;
    public PaymentResult Pay(decimal amount) => new(true, PaymentStatus.Pending, "To be collected by the shipper.");
    public PaymentResult Refund(decimal amount) => new(true, PaymentStatus.NotApplicable, "Nothing was collected.");
}

/// <summary>Chooses the payment class by method code and customer type (BR13, BR14).</summary>
public sealed class PaymentMethodRegistry
{
    private readonly IReadOnlyList<IPaymentMethod> _methods;
    public PaymentMethodRegistry(IEnumerable<IPaymentMethod> methods) => _methods = methods.ToList();

    public IReadOnlyList<IPaymentMethod> GetAvailable(CustomerType type, decimal? total = null) =>
        _methods.Where(m => m.IsAvailableFor(type) && (total is null || m.IsAllowedForTotal(total.Value))).ToList();

    public IPaymentMethod Resolve(string code, CustomerType type, decimal total)
    {
        var m = _methods.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase))
                ?? throw new BusinessRuleException("BR13", $"Unknown payment method '{code}'.");
        if (!m.IsAvailableFor(type))
            throw new BusinessRuleException("BR13", $"{m.DisplayName} is not offered to this customer group.");
        if (!m.IsAllowedForTotal(total))
            throw new BusinessRuleException("BR14", "Cash on Delivery is only allowed up to 1,000,000 VND.");
        return m;
    }
}
