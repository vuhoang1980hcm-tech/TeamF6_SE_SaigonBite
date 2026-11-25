using SaigonBite.Core.Domain;
using SaigonBite.Core.Pricing;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>EP/BVA tests for BR1-BR12 (test IDs from the Team Workbook).</summary>
public class PricingServiceTests
{
    private readonly PricingService _svc = new();

    // ---- BR1 minimum subtotal: T-01, T-02, T-03
    [Fact] public void T01_BR1_Subtotal_49999_Rejected() => AssertRule("BR1", () => _svc.Calculate(Input(s: 49_999)));
    [Fact] public void T02_BR1_Subtotal_50000_Accepted() => Assert.Equal(65_000m, _svc.Calculate(Input(s: 50_000)).Total);
    [Fact] public void T03_BR1_Subtotal_150000_Accepted() => Assert.Equal(165_000m, _svc.Calculate(Input(s: 150_000)).Total);

    // ---- BR2 distance: T-04, T-05
    [Fact] public void T04_BR2_Distance_8_0_Accepted() => Assert.Equal(51_000m, _svc.Calculate(Input(km: 8.0)).D);
    [Fact] public void T05_BR2_Distance_8_01_Rejected() => AssertRule("BR2", () => _svc.Calculate(Input(km: 8.01)));

    // ---- BR3 delivery fee bands: T-06 .. T-10
    [Theory]
    [InlineData("T-06", 2.0, 15_000)]
    [InlineData("T-07", 2.01, 20_000)]
    [InlineData("T-08", 5.0, 30_000)]
    [InlineData("T-09", 5.01, 37_000)]
    [InlineData("T-10", 8.0, 51_000)]
    public void T06_to_T10_BR3_DeliveryFeeBands(string id, double km, int expectedD) =>
        Assert.Equal(expectedD, _svc.Calculate(Input(km: km)).D);

    // ---- BR4 rush hour: T-11 .. T-18 (D = 15,000 so R = 3,000 inside a window)
    [Theory]
    [InlineData("T-11", "10:59", 0)]
    [InlineData("T-12", "11:00", 3_000)]
    [InlineData("T-13", "12:59", 3_000)]
    [InlineData("T-14", "13:00", 0)]
    [InlineData("T-15", "17:29", 0)]
    [InlineData("T-16", "17:30", 3_000)]
    [InlineData("T-17", "19:29", 3_000)]
    [InlineData("T-18", "19:30", 0)]
    public void T11_to_T18_BR4_RushHourWindows(string id, string time, int expectedR) =>
        Assert.Equal(expectedR, _svc.Calculate(Input(time: time)).R);

    // ---- BR6 free delivery + BR5 rain: T-19, T-20
    [Fact]
    public void T19_BR6_Subtotal_299999_DeliveryNotWaived()
    {
        var b = _svc.Calculate(Input(s: 299_999));
        Assert.False(b.DeliveryWaived);
        Assert.Equal(15_000m, b.D);
    }

    [Fact]
    public void T20_BR6_BR5_Subtotal_300000_Waived_RainStillApplies()
    {
        var b = _svc.Calculate(Input(s: 300_000, time: "12:00", rain: true));
        Assert.Equal(0m, b.D);
        Assert.Equal(0m, b.R);
        Assert.Equal(10_000m, b.R2);
        Assert.Equal(310_000m, b.Total);
    }

    // ---- BR7 Quiet Kitchen: T-21, T-22 (exact fraction, A-03)
    [Fact] public void T21_BR7_Load29_GetsDiscount() => Assert.Equal(15_000m, _svc.Calculate(Input(active: 29)).Q);
    [Fact] public void T22_BR7_Load30_NoDiscount() => Assert.Equal(0m, _svc.Calculate(Input(active: 30)).Q);

    // ---- BR8 hub load protection: T-23, T-24
    [Fact] public void T23_BR8_Load89_Accepted() => Assert.True(_svc.Calculate(Input(active: 89)).Total > 0);
    [Fact] public void T24_BR8_Load90_Rejected() => AssertRule("BR8", () => _svc.Calculate(Input(active: 90)));

    // ---- BR9 voucher: T-25 .. T-28
    [Fact]
    public void T25_BR9_PercentVoucher_Capped()
    {
        var b = _svc.Calculate(Input(s: 200_000, v: Voucher(VoucherType.Percent, 20, max: 30_000)));
        Assert.Equal(30_000m, b.V);
        Assert.Equal(185_000m, b.Total);
    }

    [Fact]
    public void T26_BR9_FixedVoucher_NeverExceeds_S_minus_Q()
    {
        var b = _svc.Calculate(Input(s: 60_000, active: 0, v: Voucher(VoucherType.Fixed, 100_000)));
        Assert.Equal(6_000m, b.Q);
        Assert.Equal(54_000m, b.V);
    }

    [Fact] public void T27_BR9_SubtotalBelowVoucherMinimum_Rejected() =>
        AssertRule("BR9", () => _svc.Calculate(Input(s: 100_000, v: Voucher(VoucherType.Fixed, 10_000, min: 150_000))));

    [Fact] public void T28_BR9_ExpiredVoucher_Rejected() =>
        AssertRule("BR9", () => _svc.Calculate(Input(v: Voucher(VoucherType.Fixed, 10_000, validToDays: -1))));

    // ---- BR11 rounding: T-29, T-30, T-31
    [Theory]
    [InlineData("T-29", 1_499, 1_000)]
    [InlineData("T-30", 1_500, 2_000)]
    [InlineData("T-31", 1_501, 2_000)]
    public void T29_to_T31_BR11_Rounding(string id, int raw, int expected) =>
        Assert.Equal(expected, PricingRules.RoundToThousand(raw));

    // ---- BR12 quantity / lines: T-32 .. T-36
    [Fact] public void T32_BR12_Quantity20_Accepted() => PricingRules.ValidateLines(new[] { 20 });
    [Fact] public void T33_BR12_Quantity21_Rejected() => AssertRule("BR12", () => PricingRules.ValidateLines(new[] { 21 }));
    [Fact] public void T34_BR12_Quantity0_Rejected() => AssertRule("BR12", () => PricingRules.ValidateLines(new[] { 0 }));
    [Fact] public void T35_BR12_30Lines_Accepted() => PricingRules.ValidateLines(Enumerable.Repeat(1, 30).ToArray());
    [Fact] public void T36_BR12_31Lines_Rejected() => AssertRule("BR12", () => PricingRules.ValidateLines(Enumerable.Repeat(1, 31).ToArray()));

    // ---- T-39 worked example (BR10 calculation order): S 150,000, 4.2 km, load 0%, 12:00
    [Fact]
    public void T39_BR10_WorkedExample_171000()
    {
        var b = _svc.Calculate(Input(s: 150_000, km: 4.2, time: "12:00", active: 0));
        Assert.Equal(15_000m, b.Q);
        Assert.Equal(30_000m, b.D);
        Assert.Equal(6_000m, b.R);
        Assert.Equal(171_000m, b.Total);
    }

    // ---- extra: order of steps matters (percent voucher applies to S - Q, rounding only once)
    [Fact]
    public void Extra_PercentVoucher_UsesSubtotalAfterQuietDiscount()
    {
        var b = _svc.Calculate(Input(s: 100_000, active: 0, v: Voucher(VoucherType.Percent, 10)));
        Assert.Equal(10_000m, b.Q);
        Assert.Equal(9_000m, b.V);   // 10% of (100,000 - 10,000), not of 100,000
    }

    [Fact]
    public void Extra_Rounding_AppliedOnceAtTheEnd()
    {
        // S 55,555: Q 5,555.5, D 15,000 => raw 65,000 - 0.5 + ... check raw is kept unrounded
        var b = _svc.Calculate(Input(s: 55_555, active: 0));
        Assert.Equal(55_555m - 5_555.5m + 15_000m, b.RawTotal);
        Assert.Equal(65_000m, b.Total);
    }

    [Fact]
    public void Extra_SameInput_SameOutput_Reproducible_NFR5()
    {
        var input = Input(s: 123_456, km: 3.3, time: "18:00", active: 10, rain: true);
        Assert.Equal(_svc.Calculate(input), _svc.Calculate(input));
    }

    // ---- T-43 NFR1 performance: 30 lines, 100 runs
    [Fact]
    public void T43_NFR1_Pricing_30LineOrder_100Runs_Under1500ms()
    {
        var input = Input(s: 30 * 20 * 60_000 / 20, km: 7.5, time: "12:00", active: 10, rain: true,
                          v: Voucher(VoucherType.Percent, 10, max: 50_000));
        var times = new List<double>();
        for (int i = 0; i < 100; i++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _svc.Calculate(input);
            sw.Stop();
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        Assert.True(times.Max() <= 1500, $"max {times.Max()} ms");
        Assert.True(times[94] <= 500, $"p95 {times[94]} ms");
    }
}
