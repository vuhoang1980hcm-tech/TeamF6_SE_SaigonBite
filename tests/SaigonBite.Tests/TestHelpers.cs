using SaigonBite.Core.Domain;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;
using Xunit;

namespace SaigonBite.Tests;

internal static class TestHelpers
{
    public static readonly DateTime Day = new(2026, 11, 25);

    /// <summary>Defaults: S 150,000; 2.0 km (D 15,000); 10:00 (no rush); load 50/100 (no Quiet discount); no rain; no voucher.</summary>
    public static PricingInput Input(int s = 150_000, double km = 2.0, string time = "10:00",
        int active = 50, int cap = 100, bool rain = false, VoucherInfo? v = null) =>
        new(s, (decimal)km, Day + TimeSpan.Parse(time), new HubLoad(active, cap), rain, v);

    public static VoucherInfo Voucher(VoucherType type, int value, int? max = null, int min = 0, int validToDays = 30, bool active = true) =>
        new("TEST", type, value, max, min, Day.AddDays(-10), Day.AddDays(validToDays), active);

    public static void AssertRule(string rule, Action act) =>
        Assert.Equal(rule, Assert.Throws<BusinessRuleException>(act).Rule);
}
