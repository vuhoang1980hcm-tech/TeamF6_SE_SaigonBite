using SaigonBite.Core.Domain;
using SaigonBite.Data.Services;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>UC2 tests T-56 .. T-60 plus load derivation (FR6) and role checks (FR3).</summary>
public class HubServiceTests : DbTestBase
{
    private HubService Svc() => new(Db, Auth);
    private int[] Brands() => new[] { BrandId("Pho 24") };

    [Fact]
    public void T56_FR5_Capacity0_Rejected_NoHubRowCreated()
    {
        var before = Db.Hubs.Count();
        AssertRule("FR5", () => Svc().Create(Admin, "New hub", "addr", "0", Brands()));
        Assert.Equal(before, Db.Hubs.Count());
    }

    [Fact]
    public void T57_FR5_Capacity1_Accepted_Active_Load0()
    {
        var hub = Svc().Create(Admin, "Tiny hub", "addr", "1", Brands());
        Assert.True(hub.IsActive);
        Assert.Equal(1, hub.KitchenCapacity);
        var summary = Svc().ListAll(Admin).Single(h => h.Id == hub.Id);
        Assert.Equal(0m, summary.LoadPercent);
    }

    [Theory]
    [InlineData("2.5")] [InlineData("")] [InlineData("abc")]
    public void T58_FR5_Capacity_NotWholeNumber_Rejected(string input) =>
        AssertRule("FR5", () => Svc().Create(Admin, "Bad hub", "addr", input, Brands()));

    [Fact]
    public void T59_BR12_NoBrand_Rejected_NoHubRowCreated()
    {
        var before = Db.Hubs.Count();
        AssertRule("BR12", () => Svc().Create(Admin, "No brand hub", "addr", "50", Array.Empty<int>()));
        Assert.Equal(before, Db.Hubs.Count());
    }

    [Fact]
    public void T60_A08_Deactivate_Refused_While_OrderOpen_Allowed_After_Completed()
    {
        var hub = HubByName("Hub District 1");
        var order = AddOrder(hub, OrderStatus.Confirmed);

        AssertRule("A-08", () => Svc().Deactivate(Admin, hub.Id));
        Assert.True(Db.Hubs.Single(h => h.Id == hub.Id).IsActive);

        order.Status = OrderStatus.Delivered;
        Db.SaveChanges();
        Svc().Deactivate(Admin, hub.Id);
        Assert.False(Db.Hubs.Single(h => h.Id == hub.Id).IsActive);
    }

    [Fact]
    public void FR6_Load_Counts_Only_Confirmed_And_Preparing()
    {
        var hub = HubByName("Hub Thu Duc");
        AddOrder(hub, OrderStatus.Placed);
        AddOrder(hub, OrderStatus.Confirmed);
        AddOrder(hub, OrderStatus.Preparing);
        AddOrder(hub, OrderStatus.Ready);
        AddOrder(hub, OrderStatus.Delivered);

        var load = new HubLoadService(Db).GetLoad(hub.Id);
        Assert.Equal(2, load.ActiveOrders);
        Assert.Equal(100, load.Capacity);
        Assert.Equal(2m, Svc().ListAll(Admin).Single(h => h.Id == hub.Id).LoadPercent);
    }

    [Fact]
    public void Edit_Hub_Changes_Capacity_And_Brands()
    {
        var hub = HubByName("Hub District 1");
        Svc().Update(Admin, hub.Id, "Hub District 1", "new address", "40", Brands());
        var s = Svc().ListAll(Admin).Single(h => h.Id == hub.Id);
        Assert.Equal(40, s.Capacity);
        Assert.Single(s.BrandIds);
    }

    [Fact]
    public void ListActive_Hides_Deactivated_Hub_But_Admin_List_Keeps_It()
    {
        var hub = HubByName("Hub Binh Thanh");
        Svc().Deactivate(Admin, hub.Id);
        Assert.DoesNotContain(Svc().ListActive(), h => h.Id == hub.Id);
        Assert.Contains(Svc().ListAll(Admin), h => h.Id == hub.Id && !h.IsActive);
        Svc().Reactivate(Admin, hub.Id);
        Assert.Contains(Svc().ListActive(), h => h.Id == hub.Id);
    }

    [Fact]
    public void FR3_NonAdmin_Cannot_Create_Or_List_Hubs()
    {
        AssertRule("FR3", () => Svc().Create(Customer, "x", "y", "10", Brands()));
        AssertRule("FR3", () => Svc().ListAll(Customer));
    }

    [Fact]
    public void FR12_HeavyRain_Flag_Admin_Only_And_Persisted()
    {
        var settings = new SettingsService(Db, Auth);
        Assert.False(settings.IsHeavyRain());
        AssertRule("FR3", () => settings.SetHeavyRain(Customer, true));
        settings.SetHeavyRain(Admin, true);
        Assert.True(settings.IsHeavyRain());
    }
}
