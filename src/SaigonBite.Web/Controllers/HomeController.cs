using Microsoft.AspNetCore.Mvc;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

public class HomeController : Controller
{
    private readonly HubService _hubs;
    private readonly MenuService _menu;
    public HomeController(HubService hubs, MenuService menu) { _hubs = hubs; _menu = menu; }

    public IActionResult Index(int? hubId)
    {
        var hubs = _hubs.ListActive();
        // A full hub (load 90% or above) cannot be chosen (FR15).
        var selected = hubs.FirstOrDefault(h => h.Id == hubId && !h.IsFull);
        return View(new HomeViewModel
        {
            Hubs = hubs,
            SelectedHubId = selected?.Id,
            Menu = selected is null ? new List<MenuEntry>() : _menu.GetMenuForHub(selected.Id)
        });
    }
}
