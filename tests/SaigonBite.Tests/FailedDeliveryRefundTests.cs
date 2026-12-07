using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>A-02 (revised): a failed delivery refunds an online-paid order in full. T-130 and up.</summary>
public class FailedDeliveryRefundTests : ServiceTestBase
{
    private Order Reload(int id) => Db.Orders.AsNoTracking().Include(o => o.History).Include(o => o.Payment).Single(o => o.Id == id);

    private void ToOutForDelivery(Order o)
    {
        var k = KitchenOf(D1);
        Fulfil.Confirm(k, o.Id); Fulfil.Prepare(k, o.Id); Fulfil.MarkReady(k, o.Id);
        Fulfil.PickUp(ShipperOf(D1), o.Id);
    }

    [Fact]
    public void T130_A02_Failed_Delivery_Of_A_Local_Online_Payment_Is_Refunded_In_Full()
    {
        var o = Place(LocalActor);                                   // MoMo
        ToOutForDelivery(o);

        Fulfil.ReportFailed(ShipperOf(D1), o.Id, "Customer unreachable");

        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.Failed, saved.Status);
        Assert.Equal(PaymentStatus.Refunded, saved.Payment!.Status);
        Assert.Equal(saved.Payment.Amount, saved.Payment.RefundedAmount);
        Assert.Equal(saved.Total, saved.Payment.RefundedAmount);
    }

    [Fact]
    public void T131_A02_Failed_Delivery_Of_A_Tourist_PayPal_Payment_Is_Refunded_In_Full()
    {
        var o = Place(TouristActor, StandardRequest(payment: PaymentCodes.PayPal));
        ToOutForDelivery(o);

        Fulfil.ReportFailed(ShipperOf(D1), o.Id, "Hotel reception refused the parcel");

        var saved = Reload(o.Id);
        Assert.Equal(PaymentStatus.Refunded, saved.Payment!.Status);
        Assert.Equal(saved.Total, saved.Payment.RefundedAmount);
    }

    [Fact]
    public void T132_A02_Failed_Cash_On_Delivery_Order_Has_Nothing_To_Refund()
    {
        var o = Place(LocalActor, StandardRequest(payment: PaymentCodes.CashOnDelivery));
        ToOutForDelivery(o);

        Fulfil.ReportFailed(ShipperOf(D1), o.Id, "Customer unreachable");

        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.Failed, saved.Status);
        Assert.False(saved.CashCollected);
        Assert.Equal(0m, saved.Payment!.RefundedAmount);
        Assert.NotEqual(PaymentStatus.Refunded, saved.Payment.Status);
    }

    [Fact]
    public void T133_A02_Failed_Delivery_Without_A_Reason_Is_Rejected_And_Nothing_Is_Refunded()
    {
        var o = Place(LocalActor);
        ToOutForDelivery(o);

        AssertRule("BR15", () => Fulfil.ReportFailed(ShipperOf(D1), o.Id, ""));

        var saved = Reload(o.Id);
        Assert.Equal(OrderStatus.OutForDelivery, saved.Status);
        Assert.Equal(PaymentStatus.Paid, saved.Payment!.Status);
        Assert.Equal(0m, saved.Payment.RefundedAmount);
    }
}
