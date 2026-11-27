using System.Globalization;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;

namespace SaigonBite.Data.Services;

public sealed record MenuAdminItem(int Id, string Name, string Description, decimal Price, bool IsAvailable, bool IsActive);
public sealed record MenuAdminBrand(int Id, string Name, string Category, bool IsActive, IReadOnlyList<MenuAdminItem> Items);

/// <summary>UC4: brands and menu items with soft delete (FR7).</summary>
public sealed class MenuAdminService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;
    public MenuAdminService(AppDbContext db, AuthorizationService auth) { _db = db; _auth = auth; }

    public IReadOnlyList<MenuAdminBrand> List(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Admin);
        return _db.Brands.Include(b => b.MenuItems).OrderBy(b => b.Name).ToList()
            .Select(b => new MenuAdminBrand(b.Id, b.Name, b.Category, b.IsActive,
                b.MenuItems.OrderBy(m => m.Name).Select(m => new MenuAdminItem(m.Id, m.Name, m.Description, m.Price, m.IsAvailable, m.IsActive)).ToList()))
            .ToList();
    }

    public Brand SaveBrand(Actor actor, int? id, string? name, string? category)
    {
        _auth.EnsureRole(actor, Role.Admin);
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException("FR7", "Brand name is required.");
        if (string.IsNullOrWhiteSpace(category)) throw new BusinessRuleException("FR7", "Brand category is required.");
        var brand = id is int i ? _db.Brands.Single(b => b.Id == i) : _db.Brands.Add(new Brand()).Entity;
        brand.Name = name.Trim();
        brand.Category = category.Trim();
        _db.SaveChanges();
        return brand;
    }

    public void SetBrandActive(Actor actor, int id, bool active)
    {
        _auth.EnsureRole(actor, Role.Admin);
        _db.Brands.Single(b => b.Id == id).IsActive = active;
        _db.SaveChanges();
    }

    /// <summary>Price is a whole number of VND, greater than 0 (FR7).</summary>
    public static decimal ParsePrice(string? input)
    {
        if (!decimal.TryParse(input?.Trim(), NumberStyles.Number, CultureInfo.InvariantCulture, out var p)
            || p <= 0 || p != Math.Floor(p) || p > 10_000_000m)
            throw new BusinessRuleException("FR7", "Price must be a whole number of VND greater than 0.");
        return p;
    }

    public MenuItem SaveItem(Actor actor, int? id, int brandId, string? name, string? description, string? price)
    {
        _auth.EnsureRole(actor, Role.Admin);
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException("FR7", "Item name is required.");
        var p = ParsePrice(price);
        if (!_db.Brands.Any(b => b.Id == brandId)) throw new BusinessRuleException("FR7", "Choose a brand.");

        var item = id is int i ? _db.MenuItems.Single(m => m.Id == i) : _db.MenuItems.Add(new MenuItem()).Entity;
        item.BrandId = brandId;
        item.Name = name.Trim();
        item.Description = description?.Trim() ?? "";
        item.Price = p;      // old orders keep their own UnitPrice (BR17)
        _db.SaveChanges();
        return item;
    }

    public void SetItemActive(Actor actor, int id, bool active)
    {
        _auth.EnsureRole(actor, Role.Admin);
        _db.MenuItems.Single(m => m.Id == id).IsActive = active;
        _db.SaveChanges();
    }

    public void SetItemAvailable(Actor actor, int id, bool available)
    {
        _auth.EnsureRole(actor, Role.Admin);
        _db.MenuItems.Single(m => m.Id == id).IsAvailable = available;
        _db.SaveChanges();
    }
}

public sealed record VoucherInput(int? Id, string? Code, VoucherType Type, decimal Value, decimal? MaxDiscount,
                                  decimal MinSubtotal, DateTime ValidFrom, DateTime ValidTo);

/// <summary>UC5: vouchers (FR16). Usage rules (BR9) live in PricingRules.</summary>
public sealed class VoucherService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;
    public VoucherService(AppDbContext db, AuthorizationService auth) { _db = db; _auth = auth; }

    public IReadOnlyList<Voucher> List(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Admin);
        return _db.Vouchers.OrderBy(v => v.Code).ToList();
    }

    public Voucher Save(Actor actor, VoucherInput input)
    {
        _auth.EnsureRole(actor, Role.Admin);
        if (string.IsNullOrWhiteSpace(input.Code) || input.Code.Trim().Contains(' '))
            throw new BusinessRuleException("FR16", "Voucher code is required and cannot contain spaces.");
        if (input.Value <= 0) throw new BusinessRuleException("FR16", "Voucher value must be greater than 0.");
        if (input.Type == VoucherType.Percent && input.Value > 100)
            throw new BusinessRuleException("FR16", "A percent voucher cannot be more than 100%.");
        if (input.MaxDiscount is < 0) throw new BusinessRuleException("FR16", "Maximum discount cannot be negative.");
        if (input.MinSubtotal < 0) throw new BusinessRuleException("FR16", "Minimum subtotal cannot be negative.");
        if (input.ValidTo.Date < input.ValidFrom.Date) throw new BusinessRuleException("FR16", "The end date must not be before the start date.");

        var code = input.Code.Trim().ToUpperInvariant();
        if (_db.Vouchers.Any(v => v.Code == code && v.Id != (input.Id ?? 0)))
            throw new BusinessRuleException("FR16", "This voucher code already exists.");

        var v = input.Id is int i ? _db.Vouchers.Single(x => x.Id == i) : _db.Vouchers.Add(new Voucher()).Entity;
        v.Code = code;
        v.Type = input.Type;
        v.Value = input.Value;
        v.MaxDiscount = input.MaxDiscount;
        v.MinSubtotal = input.MinSubtotal;
        v.ValidFrom = input.ValidFrom.Date;
        v.ValidTo = input.ValidTo.Date.AddDays(1).AddSeconds(-1);   // valid until the end of the last day
        _db.SaveChanges();
        return v;
    }

    public void SetActive(Actor actor, int id, bool active)
    {
        _auth.EnsureRole(actor, Role.Admin);
        _db.Vouchers.Single(v => v.Id == id).IsActive = active;
        _db.SaveChanges();
    }
}
