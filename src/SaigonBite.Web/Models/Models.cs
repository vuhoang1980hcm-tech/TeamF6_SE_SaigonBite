using System.Globalization;
using System.Security.Claims;
using SaigonBite.Core.Domain;
using SaigonBite.Data.Services;

namespace SaigonBite.Web.Models;

public static class Fmt
{
    public static string Vnd(decimal v) => v.ToString("N0", CultureInfo.InvariantCulture) + " VND";
    public static string Pct(decimal v) => v.ToString("0.#", CultureInfo.InvariantCulture) + "%";
}

public static class ClaimsExtensions
{
    /// <summary>Turns the logged-in cookie principal into the Actor the business layer checks (FR3).</summary>
    public static Actor ToActor(this ClaimsPrincipal p)
    {
        var id = int.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var role = Enum.Parse<Role>(p.FindFirstValue(ClaimTypes.Role)!);
        int? hubId = int.TryParse(p.FindFirstValue("HubId"), out var h) ? h : null;
        return new Actor(id, role, hubId);
    }
}

public class HomeViewModel
{
    public IReadOnlyList<HubSummary> Hubs { get; set; } = new List<HubSummary>();
    public int? SelectedHubId { get; set; }
    public IReadOnlyList<MenuEntry> Menu { get; set; } = new List<MenuEntry>();
}

public class HubFormModel
{
    public int? Id { get; set; }
    public string? Name { get; set; }
    public string? Address { get; set; }
    public string? Capacity { get; set; }
    public List<int> BrandIds { get; set; } = new();
}

public class HubsPageViewModel
{
    public IReadOnlyList<HubSummary> Hubs { get; set; } = new List<HubSummary>();
    public IReadOnlyList<BrandOption> Brands { get; set; } = new List<BrandOption>();
    public HubFormModel Form { get; set; } = new();
    public bool HeavyRain { get; set; }
}
