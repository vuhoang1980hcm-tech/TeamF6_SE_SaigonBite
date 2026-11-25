using SaigonBite.Core.Hubs;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

public class HubRulesTests
{
    [Fact] public void T56_FR5_Capacity0_Rejected() => AssertRule("FR5", () => HubRules.ParseCapacity("0"));
    [Fact] public void T57_FR5_Capacity1_Accepted() => Assert.Equal(1, HubRules.ParseCapacity("1"));

    [Theory]
    [InlineData("2.5")] [InlineData("")] [InlineData(null)] [InlineData("abc")] [InlineData("-3")]
    public void T58_FR5_Capacity_NotWholeNumber_Rejected(string? input) => AssertRule("FR5", () => HubRules.ParseCapacity(input));

    [Fact] public void T59_BR12_Hub_Needs_AtLeastOneBrand() => AssertRule("BR12", () => HubRules.ValidateBrandCount(0));
    [Fact] public void Hub_With_OneBrand_Is_Valid() => HubRules.ValidateBrandCount(1);
    [Fact] public void Hub_Name_Required() => AssertRule("FR5", () => HubRules.ValidateName("  "));
}
