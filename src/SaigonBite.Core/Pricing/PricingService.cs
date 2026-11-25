namespace SaigonBite.Core.Pricing;

using SaigonBite.Core.Shared;

/// <summary>
/// The ONE place where the price is built (BR10): S, Q, V, F = S - Q - V, D (+ waiver), R, R2, raw total, round once.
/// Pure function: no database access, same input gives same output (NFR1, NFR5).
/// </summary>
public sealed class PricingService : IPricingService
{
    public PriceBreakdown Calculate(PricingInput input)
    {
        var s = input.Subtotal;

        if (s < PricingRules.MinSubtotal)
            throw new BusinessRuleException("BR1", "Item subtotal must be at least 50,000 VND.");
        if (input.DistanceKm < 0 || input.DistanceKm > PricingRules.MaxDistanceKm)
            throw new BusinessRuleException("BR2", "Delivery distance is more than 8.0 km.");
        if (!input.Load.IsValid)
            throw new BusinessRuleException("FR5", "Hub capacity must be a whole number of at least 1.");
        if (input.Load.IsFull)
            throw new BusinessRuleException("BR8", "This hub is full (load 90% or above). Please choose another hub.");

        var q = input.Load.IsQuiet ? s * PricingRules.QuietDiscountRate : 0m;                                   // BR7
        var v = input.Voucher is null ? 0m : PricingRules.VoucherDiscount(input.Voucher, s, q, input.PlacedAt); // BR9
        var f = s - q - v;

        var d = PricingRules.DeliveryFee(input.DistanceKm);                                                     // BR3
        var r = PricingRules.IsRushHour(input.PlacedAt) ? d * PricingRules.RushRate : 0m;                       // BR4
        var waived = s >= PricingRules.FreeDeliveryThreshold;                                                   // BR6
        if (waived) { d = 0m; r = 0m; }
        var r2 = input.HeavyRain ? PricingRules.HeavyRainSurcharge : 0m;                                        // BR5 (still applies when waived)

        var raw = f + d + r + r2;
        var total = PricingRules.RoundToThousand(raw);                                                          // BR11
        return new PriceBreakdown(s, q, v, f, d, r, r2, raw, total, waived);
    }
}
