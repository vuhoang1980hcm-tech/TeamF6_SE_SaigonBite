using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

[Authorize(Roles = "Shipper")]
public class ShipperController : Controller
{
    private readonly FulfilmentService _fulfil;
    public ShipperController(FulfilmentService fulfil) => _fulfil = fulfil;

    public IActionResult Index() => View(_fulfil.ShipperBoard(User.ToActor()));

    private IActionResult Run(Action action, string ok)
    {
        try { action(); TempData["Ok"] = ok; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken] public IActionResult PickUp(int id) => Run(() => _fulfil.PickUp(User.ToActor(), id), "Picked up.");
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Delivered(int id, bool cashCollected) => Run(() => _fulfil.MarkDelivered(User.ToActor(), id, cashCollected), "Marked as delivered.");
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Failed(int id, string? reason) => Run(() => _fulfil.ReportFailed(User.ToActor(), id, reason), "Failed delivery recorded.");
}
