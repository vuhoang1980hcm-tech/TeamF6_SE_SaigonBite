using Microsoft.EntityFrameworkCore;

namespace SaigonBite.Data.Services;

public sealed record BrandOption(int Id, string Name);
public sealed record MenuEntry(int Id, string Brand, string Name, string Description, decimal Price);

/// <summary>Read side of UC4 for the ordering page (FR7, BR12): only Available items of brands the hub operates.</summary>
public sealed class MenuService
{
    private readonly AppDbContext _db;
    public MenuService(AppDbContext db) => _db = db;

    public IReadOnlyList<BrandOption> GetBrands() =>
        _db.Brands.Where(b => b.IsActive).OrderBy(b => b.Name).Select(b => new BrandOption(b.Id, b.Name)).ToList();

    public IReadOnlyList<MenuEntry> GetMenuForHub(int hubId)
    {
        var brandIds = _db.HubBrands.Where(x => x.HubId == hubId).Select(x => x.BrandId);
        return _db.MenuItems
            .Where(m => brandIds.Contains(m.BrandId) && m.IsActive && m.IsAvailable && m.Brand!.IsActive)
            .OrderBy(m => m.Brand!.Name).ThenBy(m => m.Name)
            .Select(m => new MenuEntry(m.Id, m.Brand!.Name, m.Name, m.Description, m.Price))
            .ToList();
    }
}
