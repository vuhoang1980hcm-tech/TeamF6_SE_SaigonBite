using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

[Authorize(Roles = "KitchenStaff")]
public class KitchenController : Controller
{
    private readonly FulfilmentService _fulfil;
    private readonly OrderService _orders;
    public KitchenController(FulfilmentService fulfil, OrderService orders) { _fulfil = fulfil; _orders = orders; }

    public IActionResult Index()
    {
        try { return View(_fulfil.KitchenQueue(User.ToActor())); }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; return RedirectToAction("Index", "Home"); }
    }

    private IActionResult Run(Action action, string ok)
    {
        try { action(); TempData["Ok"] = ok; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken] public IActionResult Confirm(int id) => Run(() => _fulfil.Confirm(User.ToActor(), id), "Order confirmed.");
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Prepare(int id) => Run(() => _fulfil.Prepare(User.ToActor(), id), "Preparing started.");
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Ready(int id) => Run(() => _fulfil.MarkReady(User.ToActor(), id), "Order is ready; a shipper was assigned.");
    [HttpPost, ValidateAntiForgeryToken] public IActionResult Reject(int id, string? reason) => Run(() => _orders.CancelOrder(User.ToActor(), id, reason), "Order rejected.");
}
