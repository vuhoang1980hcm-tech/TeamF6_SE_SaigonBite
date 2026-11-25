namespace SaigonBite.Core.Pricing;

using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;

/// <summary>Every numeric threshold of BR1-BR14 lives here (NFR2, NFR7).</summary>
public static class PricingRules
{
    public const decimal MinSubtotal = 50_000m;            // BR1
    public const decimal MaxDistanceKm = 8.0m;             // BR2
    public const decimal FreeDeliveryThreshold = 300_000m; // BR6
    public const decimal QuietDiscountRate = 0.10m;        // BR7
    public const decimal RushRate = 0.20m;                 // BR4
    public const decimal HeavyRainSurcharge = 10_000m;     // BR5
    public const decimal CodLimit = 1_000_000m;            // BR14
    public const int MaxQuantityPerLine = 20;              // BR12
    public const int MaxLinesPerOrder = 30;                // BR12

    /// <summary>BR3: 15,000 to 2 km; +5,000 per started km to 5 km; +7,000 per started km to 8 km.</summary>
    public static decimal DeliveryFee(decimal km)
    {
        if (km < 0 || km > MaxDistanceKm)
            throw new BusinessRuleException("BR2", "Delivery distance must be between 0 and 8.0 km.");
        if (km <= 2.0m) return 15_000m;
        if (km <= 5.0m) return 15_000m + 5_000m * Math.Ceiling(km - 2.0m);
        return 30_000m + 7_000m * Math.Ceiling(km - 5.0m);
    }

    /// <summary>BR4: [11:00, 13:00) and [17:30, 19:30), start inclusive, end exclusive.</summary>
    public static bool IsRushHour(DateTime placedAt)
    {
        var t = placedAt.TimeOfDay;
        return (t >= new TimeSpan(11, 0, 0) && t < new TimeSpan(13, 0, 0))
            || (t >= new TimeSpan(17, 30, 0) && t < new TimeSpan(19, 30, 0));
    }

    /// <summary>BR11: nearest 1,000 VND, half rounds up. Applied once, at the end.</summary>
    public static decimal RoundToThousand(decimal raw) => Math.Floor(raw / 1000m + 0.5m) * 1000m;

    /// <summary>BR9: validate the voucher and return V. Percent applies to (S - Q) and is capped; Fixed never exceeds (S - Q).</summary>
    public static decimal VoucherDiscount(VoucherInfo v, decimal s, decimal q, DateTime placedAt)
    {
        if (!v.IsActive) throw new BusinessRuleException("BR9", "Voucher is not active.");
        if (placedAt < v.ValidFrom || placedAt > v.ValidTo) throw new BusinessRuleException("BR9", "Voucher is outside its validity dates.");
        if (s < v.MinSubtotal) throw new BusinessRuleException("BR9", "Subtotal is below the voucher's minimum subtotal.");

        var basis = s - q;
        if (v.Type == VoucherType.Percent)
        {
            var d = basis * v.Value / 100m;
            if (v.MaxDiscount.HasValue) d = Math.Min(d, v.MaxDiscount.Value);
            return Math.Min(d, basis);
        }
        return Math.Min(v.Value, basis);
    }

    /// <summary>BR12: quantity 1-20 per line, 1-30 lines per order.</summary>
    public static void ValidateLines(IReadOnlyCollection<int> quantities)
    {
        if (quantities.Count < 1 || quantities.Count > MaxLinesPerOrder)
            throw new BusinessRuleException("BR12", "An order needs between 1 and 30 lines.");
        if (quantities.Any(q => q < 1 || q > MaxQuantityPerLine))
            throw new BusinessRuleException("BR12", "Quantity per line must be between 1 and 20.");
    }
}
