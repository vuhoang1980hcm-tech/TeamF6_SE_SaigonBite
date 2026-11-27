using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Orders;
using SaigonBite.Data.Services;
using Xunit;
using static SaigonBite.Tests.TestHelpers;

namespace SaigonBite.Tests;

/// <summary>UC3 registration tests (FR1, FR2).</summary>
public class AccountServiceTests : ServiceTestBase
{
    private const string Code = AccountRules.SimulatedCode;

    [Fact] public void T96_FR1_Valid_Local_Registration_Hashes_The_Password()
    {
        var u = Accounts.RegisterLocal("An Le", "0351234567", "Password1!", Code);
        Assert.Equal("0351234567", u.Identifier);
        Assert.DoesNotContain("Password1!", u.PasswordHash);
        Assert.True(PasswordHasher.Verify("Password1!", u.PasswordHash));
    }

    [Theory]
    [InlineData("090123456")]      // 9 digits
    [InlineData("09012345678")]    // 11 digits
    [InlineData("0201234567")]     // prefix 02
    [InlineData("0601234567")]     // prefix 06
    [InlineData("090123456a")]
    [InlineData("")]
    public void T97_FR1_Invalid_Phone_Rejected(string phone) =>
        AssertRule("FR1", () => Accounts.RegisterLocal("An Le", phone, "Password1!", Code));

    [Theory]
    [InlineData("0301234567")] [InlineData("0501234567")] [InlineData("0701234567")] [InlineData("0801234567")] [InlineData("0991234567")]
    public void T98_FR1_All_Allowed_Prefixes_Accepted(string phone) =>
        Assert.Equal(phone, Accounts.RegisterLocal("An Le", phone, "Password1!", Code).Identifier);

    [Fact] public void T99_FR1_Password_7_Rejected_8_Accepted()
    {
        AssertRule("FR1", () => Accounts.RegisterLocal("An Le", "0351234567", "1234567", Code));
        Accounts.RegisterLocal("An Le", "0351234567", "12345678", Code);
    }

    [Fact] public void T100_FR1_Wrong_Otp_Or_Duplicate_Rejected()
    {
        AssertRule("FR1", () => Accounts.RegisterLocal("An Le", "0351234567", "Password1!", "000000"));
        AssertRule("FR1", () => Accounts.RegisterLocal("Dup", "0901234567", "Password1!", Code));   // seeded customer
    }

    [Fact] public void T101_FR2_Valid_Tourist_With_Hotel_And_Room()
    {
        var u = Accounts.RegisterTourist("Tom Ray", "AB1234", "Australia", "tom@example.com", "Password1!", Code, "Rex Hotel", "301");
        Assert.Equal("Rex Hotel, room 301", u.DefaultAddress);
    }

    [Theory]
    [InlineData("AB123")] [InlineData("AB12345678")] [InlineData("AB 1234")] [InlineData("AB-1234")]
    public void T102_FR2_Passport_Must_Be_6_To_9_Letters_Or_Digits(string passport) =>
        AssertRule("FR2", () => Accounts.RegisterTourist("Tom", passport, "UK", "t@x.com", "Password1!", Code, null, null));

    [Theory]
    [InlineData("A12345")] [InlineData("A12345678")]
    public void T103_FR2_Passport_Boundaries_6_And_9_Accepted(string passport) =>
        Accounts.RegisterTourist("Tom", passport, "UK", "t@x.com", "Password1!", Code, null, null);

    [Theory]
    [InlineData("not-an-email")] [InlineData("a@b")] [InlineData("")]
    public void T104_FR2_Invalid_Email_Rejected(string email) =>
        AssertRule("FR2", () => Accounts.RegisterTourist("Tom", "AB1234", "UK", email, "Password1!", Code, null, null));

    [Fact] public void T105_FR2_Nationality_Required() =>
        AssertRule("FR2", () => Accounts.RegisterTourist("Tom", "AB1234", " ", "t@x.com", "Password1!", Code, null, null));

    // ---------------- Admin (FR4)
    [Fact] public void T106_FR4_Admin_Creates_Kitchen_Staff_Linked_To_A_Hub()
    {
        var hub = HubByName(D1);
        var u = Accounts.CreateStaff(Admin, Role.KitchenStaff, "New Cook", "cook_new", "Password1!", hub.Id);
        Assert.Equal(hub.Id, ((KitchenStaff)u).HubId);
        AssertRule("FR4", () => Accounts.CreateStaff(Admin, Role.KitchenStaff, "No hub", "cook_nohub", "Password1!", null));
        AssertRule("FR4", () => Accounts.CreateStaff(Admin, Role.Customer, "x", "cust_x", "Password1!", null));
    }

    [Fact] public void T107_FR3_Non_Admin_Cannot_Manage_Users()
    {
        AssertRule("FR3", () => Accounts.ListUsers(LocalActor));
        AssertRule("FR3", () => Accounts.CreateStaff(LocalActor, Role.Admin, "x", "adm_x", "Password1!", null));
        AssertRule("FR3", () => Accounts.Deactivate(KitchenOf(D1), LocalActor.UserId));
    }

    [Fact] public void T108_FR4_Deactivate_Keeps_Past_Orders_And_Cannot_Deactivate_Self()
    {
        var o = Place(LocalActor);
        Accounts.Deactivate(Admin with { UserId = Db.Users.OfType<Admin>().First().Id + 1000 }, LocalActor.UserId);   // acting admin id differs from target
        var user = Db.Users.Single(u => u.Id == LocalActor.UserId);
        Assert.False(user.IsActive);
        Assert.Equal(user.Id, Db.Orders.Single(x => x.Id == o.Id).CustomerId);

        var adminId = Db.Users.OfType<Admin>().First().Id;
        AssertRule("A-08", () => Accounts.Deactivate(new Actor(adminId, Role.Admin), adminId));
    }

    [Fact] public void T109_A08_Shipper_With_Delivery_In_Progress_Cannot_Be_Deactivated()
    {
        var o = Place(LocalActor);
        var kitchen = KitchenOf(D1); var shipper = ShipperOf(D1);
        Fulfil.Confirm(kitchen, o.Id); Fulfil.Prepare(kitchen, o.Id); Fulfil.MarkReady(kitchen, o.Id);
        AssertRule("A-08", () => Accounts.Deactivate(Admin, shipper.UserId));
    }

    [Fact] public void T110_FR4_List_Shows_Hub_Names()
    {
        var rows = Accounts.ListUsers(Admin);
        Assert.Contains(rows, r => r.Role == Role.KitchenStaff && r.HubName == D1);
    }
}

/// <summary>UC4 and UC5 tests (FR7, FR16).</summary>
public class CatalogServiceTests : ServiceTestBase
{
    private MenuAdminService Menu() => new(Db, Auth);
    private VoucherService Vouchers() => new(Db, Auth);

    [Theory]
    [InlineData("0")] [InlineData("-5")] [InlineData("abc")] [InlineData("")] [InlineData("12.5")]
    public void T111_FR7_Invalid_Price_Rejected(string price) =>
        AssertRule("FR7", () => Menu().SaveItem(Admin, null, BrandId("Pho 24"), "Test", "d", price));

    [Fact] public void T112_FR7_Valid_Item_Is_Created_And_Orderable()
    {
        var item = Menu().SaveItem(Admin, null, BrandId("Pho 24"), "Pho tai", "Rare beef", "85000");
        var menu = new MenuService(Db).GetMenuForHub(HubByName(D1).Id);
        Assert.Contains(menu, m => m.Id == item.Id && m.Price == 85_000m);
    }

    [Fact] public void T113_FR7_Unavailable_Or_Removed_Items_Are_Hidden_From_The_Menu_And_Refused_At_Checkout()
    {
        var hubId = HubByName(D1).Id;
        var id = ItemId("Egg banh mi");
        Menu().SetItemAvailable(Admin, id, false);
        Assert.DoesNotContain(new MenuService(Db).GetMenuForHub(hubId), m => m.Id == id);

        Menu().SetItemAvailable(Admin, id, true);
        Menu().SetItemActive(Admin, id, false);
        Assert.DoesNotContain(new MenuService(Db).GetMenuForHub(hubId), m => m.Id == id);

        var req = StandardRequest() with { Lines = new[] { new OrderLineRequest(id, 2), new OrderLineRequest(ItemId("Signature beef pho"), 1) } };
        AssertRule("BR12", () => Orders.Preview(LocalActor, req));
    }

    [Fact] public void T114_BR17_Changing_A_Price_Does_Not_Change_Old_Orders()
    {
        var o = Place(LocalActor);
        Menu().SaveItem(Admin, ItemId("Signature beef pho"), BrandId("Pho 24"), "Signature beef pho", "d", "120000");
        Assert.Contains(Db.OrderLines.Where(l => l.OrderId == o.Id), l => l.UnitPrice == 90_000m);
    }

    [Fact] public void T115_FR7_Brand_Needs_Name_And_Category_And_Can_Be_Deactivated()
    {
        AssertRule("FR7", () => Menu().SaveBrand(Admin, null, "", "Cat"));
        AssertRule("FR7", () => Menu().SaveBrand(Admin, null, "Name", " "));
        var b = Menu().SaveBrand(Admin, null, "Com Tam", "Rice");
        Menu().SetBrandActive(Admin, b.Id, false);
        Assert.Contains(Menu().List(Admin), x => x.Id == b.Id && !x.IsActive);
        AssertRule("FR3", () => Menu().List(LocalActor));
    }

    // ---------------- Vouchers
    private VoucherInput V(string? code = "NEW10", VoucherType type = VoucherType.Percent, decimal value = 10, decimal? max = 20_000,
                           decimal min = 50_000, int days = 30) =>
        new(null, code, type, value, max, min, new DateTime(2026, 11, 1), new DateTime(2026, 11, 1).AddDays(days));

    [Fact] public void T116_FR16_Valid_Voucher_Saved_Uppercase()
    {
        var v = Vouchers().Save(Admin, V("new10"));
        Assert.Equal("NEW10", v.Code);
        Assert.True(v.IsActive);
    }

    [Fact] public void T117_FR16_Invalid_Vouchers_Rejected()
    {
        AssertRule("FR16", () => Vouchers().Save(Admin, V(code: "")));
        AssertRule("FR16", () => Vouchers().Save(Admin, V(value: 0)));
        AssertRule("FR16", () => Vouchers().Save(Admin, V(value: 101)));
        AssertRule("FR16", () => Vouchers().Save(Admin, V(days: -1)));
        AssertRule("FR16", () => Vouchers().Save(Admin, V(code: "SAIGON10")));       // duplicate of a seeded code
        AssertRule("FR3", () => Vouchers().Save(LocalActor, V()));
    }

    [Fact] public void T118_FR16_Fixed_Voucher_May_Exceed_100_And_Deactivated_Voucher_Is_Not_Applied()
    {
        var v = Vouchers().Save(Admin, V("FIX50", VoucherType.Fixed, 50_000, null, 0));
        Assert.Equal(VoucherType.Fixed, v.Type);

        Vouchers().SetActive(Admin, v.Id, false);
        var preview = Orders.Preview(LocalActor, StandardRequest(voucher: "FIX50"));
        Assert.NotNull(preview.VoucherMessage);
        Assert.Equal(0m, preview.Price.V);
    }

    [Fact] public void T119_FR16_Edit_Voucher_Keeps_Its_Id()
    {
        var v = Vouchers().Save(Admin, V("EDITME"));
        var again = Vouchers().Save(Admin, V("EDITME", value: 15) with { Id = v.Id });
        Assert.Equal(v.Id, again.Id);
        Assert.Equal(15m, again.Value);
    }
}
