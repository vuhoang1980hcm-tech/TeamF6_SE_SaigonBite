namespace SaigonBite.Core.Pricing;

using SaigonBite.Core.Domain;

/// <summary>Hub load as an exact fraction (A-03): never compared as a rounded percentage.</summary>
public readonly record struct HubLoad(int ActiveOrders, int Capacity)
{
    public bool IsValid => Capacity >= 1 && ActiveOrders >= 0;
    public bool IsQuiet => ActiveOrders * 100 < 30 * Capacity;   // BR7: below 30%
    public bool IsFull => ActiveOrders * 100 >= 90 * Capacity;   // BR8: 90% or above
    public decimal Percent => Capacity <= 0 ? 0 : Math.Round(ActiveOrders * 100m / Capacity, 1);
}

public sealed record VoucherInfo(
    string Code, VoucherType Type, decimal Value, decimal? MaxDiscount,
    decimal MinSubtotal, DateTime ValidFrom, DateTime ValidTo, bool IsActive);

public sealed record PricingInput(
    decimal Subtotal, decimal DistanceKm, DateTime PlacedAt, HubLoad Load,
    bool HeavyRain, VoucherInfo? Voucher = null);

public sealed record PriceBreakdown(
    decimal S, decimal Q, decimal V, decimal F, decimal D, decimal R, decimal R2,
    decimal RawTotal, decimal Total, bool DeliveryWaived);

public interface IPricingService
{
    PriceBreakdown Calculate(PricingInput input);
}
