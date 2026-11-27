using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>The [Authorize] attribute only guides the UI; every service call re-checks the role (FR3).</summary>
[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly HubService _hubs;
    private readonly MenuService _menu;
    private readonly SettingsService _settings;
    public AdminController(HubService hubs, MenuService menu, SettingsService settings)
    { _hubs = hubs; _menu = menu; _settings = settings; }

    private HubsPageViewModel BuildPage(HubFormModel form) => new()
    {
        Hubs = _hubs.ListAll(User.ToActor()),
        Brands = _menu.GetBrands(),
        Form = form,
        HeavyRain = _settings.IsHeavyRain()
    };

    [HttpGet]
    public IActionResult Hubs(int? editId)
    {
        var form = new HubFormModel();
        if (editId is int id)
        {
            var h = _hubs.ListAll(User.ToActor()).FirstOrDefault(x => x.Id == id);
            if (h is not null)
                form = new HubFormModel { Id = h.Id, Name = h.Name, Address = h.Address, Capacity = h.Capacity.ToString(), BrandIds = h.BrandIds.ToList() };
        }
        return View(BuildPage(form));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveHub(HubFormModel form)
    {
        try
        {
            var actor = User.ToActor();
            if (form.Id is int id) _hubs.Update(actor, id, form.Name, form.Address, form.Capacity, form.BrandIds);
            else _hubs.Create(actor, form.Name, form.Address, form.Capacity, form.BrandIds);
            TempData["Ok"] = "Hub saved.";
            return RedirectToAction(nameof(Hubs));
        }
        catch (BusinessRuleException ex)
        {
            // Stay on the form and keep what the Admin typed (UC2 E1).
            ViewData["Error"] = ex.Message;
            return View("Hubs", BuildPage(form));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult DeactivateHub(int id)
    {
        try { _hubs.Deactivate(User.ToActor(), id); TempData["Ok"] = "Hub deactivated."; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Hubs));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ReactivateHub(int id)
    {
        _hubs.Reactivate(User.ToActor(), id);
        TempData["Ok"] = "Hub reactivated.";
        return RedirectToAction(nameof(Hubs));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ToggleHeavyRain()
    {
        _settings.SetHeavyRain(User.ToActor(), !_settings.IsHeavyRain());
        return RedirectToAction(nameof(Hubs));
    }
}
