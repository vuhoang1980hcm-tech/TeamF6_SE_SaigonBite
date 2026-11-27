using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Data;
using SaigonBite.Data.Services;

namespace SaigonBite.Tests;

/// <summary>Fresh in-memory SQLite database with the demo seed for every test class instance.</summary>
public abstract class DbTestBase : IDisposable
{
    private readonly SqliteConnection _conn;
    protected readonly AppDbContext Db;
    protected readonly AuthorizationService Auth = new();
    protected static readonly Actor Admin = new(900, Role.Admin);
    protected static readonly Actor Customer = new(901, Role.Customer);

    protected DbTestBase()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        Db.Database.EnsureCreated();
        DataSeeder.Seed(Db);
    }

    protected int BrandId(string name) => Db.Brands.Single(b => b.Name == name).Id;
    protected Hub HubByName(string name) => Db.Hubs.Single(h => h.Name == name);

    protected Order AddOrder(Hub hub, OrderStatus status)
    {
        var customer = Db.Users.OfType<LocalCustomer>().First();
        var o = Order.CreatePlaced(customer.Id, hub.Id, PaymentCodes.MoMo, 100_000m, new DateTime(2026, 11, 25, 12, 0, 0));
        o.Status = status;
        Db.Orders.Add(o);
        Db.SaveChanges();
        return o;
    }

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}
