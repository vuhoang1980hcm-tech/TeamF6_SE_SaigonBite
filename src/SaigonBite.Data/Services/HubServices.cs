using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Hubs;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;

namespace SaigonBite.Data.Services;

public sealed record HubSummary(
    int Id, string Name, string Address, int Capacity, bool IsActive,
    int ActiveOrders, decimal LoadPercent, bool IsQuiet, bool IsFull, IReadOnlyList<int> BrandIds);

/// <summary>Derives the load from Confirmed + Preparing orders; it is never stored (FR6, BR8).</summary>
public sealed class HubLoadService
{
    private readonly AppDbContext _db;
    public HubLoadService(AppDbContext db) => _db = db;

    public HubLoad GetLoad(int hubId)
    {
        var capacity = _db.Hubs.Where(h => h.Id == hubId).Select(h => h.KitchenCapacity).Single();
        var active = _db.Orders.Count(o => o.HubId == hubId &&
            (o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing));
        return new HubLoad(active, capacity);
    }
}

/// <summary>UC2 - Manage Hubs and Capacity (FR5, FR6).</summary>
public sealed class HubService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;

    public HubService(AppDbContext db, AuthorizationService auth) { _db = db; _auth = auth; }

    private List<HubSummary> Summaries(IQueryable<Hub> query)
    {
        var counts = _db.Orders
            .Where(o => o.Status == OrderStatus.Confirmed || o.Status == OrderStatus.Preparing)
            .GroupBy(o => o.HubId)
            .Select(g => new { HubId = g.Key, N = g.Count() })
            .ToDictionary(x => x.HubId, x => x.N);

        return query.Include(h => h.HubBrands).OrderBy(h => h.Name).ToList().Select(h =>
        {
            var load = new HubLoad(counts.GetValueOrDefault(h.Id), h.KitchenCapacity);
            return new HubSummary(h.Id, h.Name, h.Address, h.KitchenCapacity, h.IsActive,
                load.ActiveOrders, load.Percent, load.IsQuiet, load.IsFull,
                h.HubBrands.Select(x => x.BrandId).ToList());
        }).ToList();
    }

    /// <summary>Admin list: all hubs, active and inactive.</summary>
    public IReadOnlyList<HubSummary> ListAll(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Admin);
        return Summaries(_db.Hubs);
    }

    /// <summary>Customer ordering page: active hubs only, with load badges (UC1 step 1).</summary>
    public IReadOnlyList<HubSummary> ListActive() => Summaries(_db.Hubs.Where(h => h.IsActive));

    public Hub Create(Actor actor, string? name, string? address, string? capacityInput, IReadOnlyCollection<int> brandIds)
    {
        _auth.EnsureRole(actor, Role.Admin);
        HubRules.ValidateName(name);
        var capacity = HubRules.ParseCapacity(capacityInput);
        var brands = _db.Brands.Where(b => brandIds.Contains(b.Id) && b.IsActive).ToList();
        HubRules.ValidateBrandCount(brands.Count);

        var hub = new Hub { Name = name!.Trim(), Address = address?.Trim() ?? "", KitchenCapacity = capacity, IsActive = true };
        foreach (var b in brands) hub.HubBrands.Add(new HubBrand { Brand = b });
        _db.Hubs.Add(hub);
        _db.SaveChanges();
        return hub;
    }

    public Hub Update(Actor actor, int hubId, string? name, string? address, string? capacityInput, IReadOnlyCollection<int> brandIds)
    {
        _auth.EnsureRole(actor, Role.Admin);
        HubRules.ValidateName(name);
        var capacity = HubRules.ParseCapacity(capacityInput);
        var brands = _db.Brands.Where(b => brandIds.Contains(b.Id) && b.IsActive).ToList();
        HubRules.ValidateBrandCount(brands.Count);

        var hub = _db.Hubs.Include(h => h.HubBrands).Single(h => h.Id == hubId);
        hub.Name = name!.Trim();
        hub.Address = address?.Trim() ?? "";
        hub.KitchenCapacity = capacity;

        var wanted = brands.Select(b => b.Id).ToHashSet();
        foreach (var hb in hub.HubBrands.Where(x => !wanted.Contains(x.BrandId)).ToList())
            hub.HubBrands.Remove(hb);
        foreach (var id in wanted.Where(id => hub.HubBrands.All(x => x.BrandId != id)))
            hub.HubBrands.Add(new HubBrand { HubId = hub.Id, BrandId = id });

        _db.SaveChanges();
        return hub;
    }

    /// <summary>Soft delete. Refused while the hub still has orders that are not Delivered, Cancelled or Failed (A-08).</summary>
    public void Deactivate(Actor actor, int hubId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var hub = _db.Hubs.Single(h => h.Id == hubId);
        var hasOpenOrders = _db.Orders.Any(o => o.HubId == hubId &&
            o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Failed);
        if (hasOpenOrders)
            throw new BusinessRuleException("A-08", "This hub still has open orders. Complete or cancel them first.");
        hub.IsActive = false;
        _db.SaveChanges();
    }

    public void Reactivate(Actor actor, int hubId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        _db.Hubs.Single(h => h.Id == hubId).IsActive = true;
        _db.SaveChanges();
    }
}

/// <summary>Global heavy-rain flag (FR12, A-12). Only an Admin may change it.</summary>
public sealed class SettingsService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;
    public SettingsService(AppDbContext db, AuthorizationService auth) { _db = db; _auth = auth; }

    public bool IsHeavyRain() =>
        _db.SystemSettings.Where(s => s.Key == SystemSetting.HeavyRainKey).Select(s => s.Value).FirstOrDefault() == "true";

    public void SetHeavyRain(Actor actor, bool on)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var s = _db.SystemSettings.FirstOrDefault(x => x.Key == SystemSetting.HeavyRainKey);
        if (s is null) _db.SystemSettings.Add(new SystemSetting { Key = SystemSetting.HeavyRainKey, Value = on ? "true" : "false" });
        else s.Value = on ? "true" : "false";
        _db.SaveChanges();
    }
}
