using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Data;
using Xunit;

namespace SaigonBite.Tests;

public class PasswordHasherTests
{
    [Fact] public void NFR4_Hash_Is_Not_Plaintext_And_Verifies()
    {
        var h = PasswordHasher.Hash("Password1!");
        Assert.DoesNotContain("Password1!", h);
        Assert.True(PasswordHasher.Verify("Password1!", h));
        Assert.False(PasswordHasher.Verify("password1!", h));
    }

    [Fact] public void NFR4_Same_Password_Gets_Different_Salt() =>
        Assert.NotEqual(PasswordHasher.Hash("Password1!"), PasswordHasher.Hash("Password1!"));

    [Fact] public void Malformed_Hash_Does_Not_Verify() => Assert.False(PasswordHasher.Verify("x", "garbage"));
}

public class DataLayerTests : DbTestBase
{
    [Fact]
    public void Seed_Creates_Demo_Data_And_Both_Customer_Types_In_One_Table()
    {
        Assert.Equal(3, Db.Hubs.Count());
        Assert.Single(Db.Users.OfType<LocalCustomer>());
        Assert.Single(Db.Users.OfType<ForeignTourist>());
        Assert.Equal(1, Db.Users.OfType<Admin>().Count());
    }

    [Fact]
    public void NFR4_Seeded_Passwords_Are_Hashed()
    {
        Assert.All(Db.Users.ToList(), u =>
        {
            Assert.DoesNotContain(DataSeeder.DemoPassword, u.PasswordHash);
            Assert.True(PasswordHasher.Verify(DataSeeder.DemoPassword, u.PasswordHash));
        });
    }

    [Fact]
    public void Seed_Is_Idempotent()
    {
        var users = Db.Users.Count();
        DataSeeder.Seed(Db);
        Assert.Equal(users, Db.Users.Count());
    }

    [Fact]
    public void Identifier_Is_Unique()
    {
        Db.Users.Add(new Admin { FullName = "Dup", Identifier = "admin", PasswordHash = "x" });
        Assert.Throws<Microsoft.EntityFrameworkCore.DbUpdateException>(() => Db.SaveChanges());
    }

    [Fact]
    public void Order_Roundtrip_Keeps_Snapshot_And_History()
    {
        var hub = HubByName("Hub District 1");
        var o = AddOrder(hub, SaigonBite.Core.Domain.OrderStatus.Placed);
        o.SnapActiveOrders = 5; o.SnapCapacity = 100; o.SnapHeavyRain = true; o.QuietDiscount = 5555.5m;
        Db.SaveChanges();
        Db.ChangeTracker.Clear();

        var back = Db.Orders.Single(x => x.Id == o.Id);
        Assert.Equal(5, back.SnapActiveOrders);
        Assert.True(back.SnapHeavyRain);
        Assert.Equal(5555.5m, back.QuietDiscount);
        Assert.Single(Db.OrderStatusHistories.Where(h => h.OrderId == o.Id));
    }
}
