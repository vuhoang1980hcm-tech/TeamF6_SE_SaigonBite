using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;

namespace SaigonBite.Data;

/// <summary>Demo data for the live demo. Every demo account uses the password Password1!</summary>
public static class DataSeeder
{
    public const string DemoPassword = "Password1!";

    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        var pho = new Brand { Name = "Pho 24", Category = "Vietnamese noodles" };
        var banhMi = new Brand { Name = "Banh Mi Saigon", Category = "Sandwiches" };
        db.Brands.AddRange(pho, banhMi);

        db.MenuItems.AddRange(
            new MenuItem { Brand = pho, Name = "Signature beef pho", Description = "Slow-simmered broth, sliced beef & fresh herbs", Price = 90_000 },
            new MenuItem { Brand = pho, Name = "Chicken pho", Description = "Clear chicken broth, rice noodles & herbs", Price = 75_000 },
            new MenuItem { Brand = banhMi, Name = "Grilled pork banh mi", Description = "Chargrilled pork, pickled vegetables & house sauce", Price = 60_000 },
            new MenuItem { Brand = banhMi, Name = "Egg banh mi", Description = "Fried egg, pate and herbs", Price = 45_000 });

        var hubs = new[]
        {
            new Hub { Name = "Hub District 1", Address = "12 Nguyen Hue, District 1", KitchenCapacity = 100 },
            new Hub { Name = "Hub Thu Duc", Address = "45 Vo Van Ngan, Thu Duc", KitchenCapacity = 100 },
            new Hub { Name = "Hub Binh Thanh", Address = "88 Xo Viet Nghe Tinh, Binh Thanh", KitchenCapacity = 100 },
        };
        foreach (var h in hubs)
        {
            h.HubBrands.Add(new HubBrand { Brand = pho });
            h.HubBrands.Add(new HubBrand { Brand = banhMi });
        }
        db.Hubs.AddRange(hubs);

        db.Vouchers.AddRange(
            new Voucher { Code = "SAIGON10", Type = VoucherType.Percent, Value = 10, MaxDiscount = 30_000, MinSubtotal = 100_000, ValidFrom = new DateTime(2026, 1, 1), ValidTo = new DateTime(2027, 12, 31) },
            new Voucher { Code = "FIXED20", Type = VoucherType.Fixed, Value = 20_000, MinSubtotal = 80_000, ValidFrom = new DateTime(2026, 1, 1), ValidTo = new DateTime(2027, 12, 31) });

        string pw() => PasswordHasher.Hash(DemoPassword);
        db.Users.Add(new Admin { FullName = "Admin", Identifier = "admin", PasswordHash = pw() });
        for (int i = 0; i < hubs.Length; i++)
        {
            db.Users.Add(new KitchenStaff { FullName = $"Kitchen {i + 1}", Identifier = $"kitchen{i + 1}", PasswordHash = pw(), Hub = hubs[i] });
            db.Users.Add(new Shipper { FullName = $"Shipper {i + 1}", Identifier = $"shipper{i + 1}", PasswordHash = pw(), Hub = hubs[i] });
        }
        db.Users.Add(new LocalCustomer { FullName = "Minh Nguyen", Identifier = "0901234567", PhoneNumber = "0901234567", PasswordHash = pw(), DefaultAddress = "12 Nguyen Hue, District 1" });
        db.Users.Add(new ForeignTourist { FullName = "Emma Smith", Identifier = "P1234567", PassportNumber = "P1234567", Nationality = "United Kingdom", Email = "emma@example.com", HotelName = "Rex Hotel", RoomNumber = "512", PasswordHash = pw() });

        db.SystemSettings.Add(new SystemSetting { Key = SystemSetting.HeavyRainKey, Value = "false" });
        db.SaveChanges();
    }
}
