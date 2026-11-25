using SaigonBite.Core.Domain;
using SaigonBite.Core.Payments;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

public class PaymentTests
{
    private static (PaymentMethodRegistry reg, MockPaymentGateway gw) Build()
    {
        var gw = new MockPaymentGateway();
        var reg = new PaymentMethodRegistry(new IPaymentMethod[]
        {
            new MoMoPayment(gw), new VnPayPayment(gw), new ApplePayPayment(gw),
            new PayPalPayment(gw), new CashOnDeliveryPayment()
        });
        return (reg, gw);
    }

    private static string[] Codes(IEnumerable<IPaymentMethod> m) => m.Select(x => x.Code).OrderBy(x => x).ToArray();

    [Fact]
    public void T40_BR13_Local_Gets_Cash_MoMo_VnPay_Only() =>
        Assert.Equal(new[] { "COD", "MOMO", "VNPAY" }, Codes(Build().reg.GetAvailable(CustomerType.Local)));

    [Fact]
    public void T41_BR13_Tourist_Gets_Cash_ApplePay_PayPal_Only() =>
        Assert.Equal(new[] { "APPLEPAY", "COD", "PAYPAL" }, Codes(Build().reg.GetAvailable(CustomerType.Tourist)));

    [Fact]
    public void T42_BR13_OtherGroupMethod_Refused()
    {
        var reg = Build().reg;
        AssertRule("BR13", () => reg.Resolve(PaymentCodes.PayPal, CustomerType.Local, 100_000));
        AssertRule("BR13", () => reg.Resolve(PaymentCodes.MoMo, CustomerType.Tourist, 100_000));
    }

    [Fact] public void T37_BR14_COD_1000000_Accepted() =>
        Assert.Equal("COD", Build().reg.Resolve("COD", CustomerType.Local, 1_000_000).Code);

    [Fact] public void T38_BR14_COD_1001000_Rejected() =>
        AssertRule("BR14", () => Build().reg.Resolve("COD", CustomerType.Local, 1_001_000));

    [Fact]
    public void BR14_COD_Hidden_From_Available_List_When_Total_Too_High() =>
        Assert.DoesNotContain("COD", Codes(Build().reg.GetAvailable(CustomerType.Local, 1_001_000)));

    [Fact]
    public void E8_GatewayDeclines_OnlinePayment_Fails()
    {
        var (reg, gw) = Build();
        gw.ForceDecline = true;
        var result = reg.Resolve("MOMO", CustomerType.Local, 100_000).Pay(100_000);
        Assert.False(result.Success);
        Assert.Equal(PaymentStatus.Failed, result.Status);
    }

    [Fact]
    public void Online_Pays_Immediately_COD_Stays_Pending()
    {
        var (reg, _) = Build();
        Assert.Equal(PaymentStatus.Paid, reg.Resolve("MOMO", CustomerType.Local, 100_000).Pay(100_000).Status);
        Assert.Equal(PaymentStatus.Pending, reg.Resolve("COD", CustomerType.Local, 100_000).Pay(100_000).Status);
    }
}
