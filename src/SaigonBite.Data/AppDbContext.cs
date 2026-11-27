using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;

namespace SaigonBite.Data;

/// <summary>Code First model (Tier 3). The database is created and changed only through EF migrations.</summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Hub> Hubs => Set<Hub>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<HubBrand> HubBrands => Set<HubBrand>();
    public DbSet<MenuItem> MenuItems => Set<MenuItem>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        // Money in VND. Two decimals so a stored component such as Q = 10% of S is never rounded (NFR5).
        cb.Properties<decimal>().HavePrecision(18, 2);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---- Users: one table, discriminator UserType
        b.Entity<User>(e =>
        {
            e.HasDiscriminator<string>("UserType")
                .HasValue<LocalCustomer>("LocalCustomer")
                .HasValue<ForeignTourist>("ForeignTourist")
                .HasValue<KitchenStaff>("KitchenStaff")
                .HasValue<Shipper>("Shipper")
                .HasValue<Admin>("Admin");
            e.HasIndex(u => u.Identifier).IsUnique();
        });
        b.Entity<HubStaff>().HasOne(s => s.Hub).WithMany().HasForeignKey(s => s.HubId).OnDelete(DeleteBehavior.Restrict);

        // ---- Hubs and brands
        b.Entity<Hub>().ToTable(t => t.HasCheckConstraint("CK_Hub_Capacity", "[KitchenCapacity] >= 1"));
        b.Entity<HubBrand>().HasKey(x => new { x.HubId, x.BrandId });
        b.Entity<HubBrand>().HasOne(x => x.Hub).WithMany(h => h.HubBrands).HasForeignKey(x => x.HubId);
        b.Entity<HubBrand>().HasOne(x => x.Brand).WithMany().HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MenuItem>().HasOne(m => m.Brand).WithMany(br => br.MenuItems).HasForeignKey(m => m.BrandId);

        b.Entity<Voucher>(e =>
        {
            e.HasIndex(v => v.Code).IsUnique();
            e.Property(v => v.Type).HasConversion<string>();
        });

        // ---- Orders
        b.Entity<Order>(e =>
        {
            e.Property(o => o.Status).HasConversion<string>();
            e.HasIndex(o => new { o.HubId, o.Status });   // fast derived load (BR8)
            e.HasIndex(o => o.PlacedAt);                  // report R1
            e.HasOne(o => o.Customer).WithMany().HasForeignKey(o => o.CustomerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.Hub).WithMany().HasForeignKey(o => o.HubId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(o => o.Voucher).WithMany().HasForeignKey(o => o.VoucherId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(o => o.Lines).WithOne().HasForeignKey(l => l.OrderId);
            e.HasMany(o => o.History).WithOne().HasForeignKey(h => h.OrderId);
            e.HasOne(o => o.Payment).WithOne().HasForeignKey<Payment>(p => p.OrderId);
        });
        b.Entity<OrderLine>().HasOne(l => l.MenuItem).WithMany().HasForeignKey(l => l.MenuItemId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<OrderStatusHistory>(e =>
        {
            e.Property(h => h.FromStatus).HasConversion<string>();
            e.Property(h => h.ToStatus).HasConversion<string>();
            e.Property(h => h.ActorRole).HasConversion<string>();
        });
        b.Entity<Payment>().Property(p => p.Status).HasConversion<string>();

        b.Entity<SystemSetting>().HasKey(s => s.Key);
    }
}
