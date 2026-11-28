using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>R1 Revenue and R2 Hub Utilization (FR27, FR28). The service re-checks the Admin role (FR3).</summary>
[Authorize(Roles = "Admin")]
public class ReportsController : Controller
{
    private readonly ReportService _reports;
    private readonly IClock _clock;
    public ReportsController(ReportService reports, IClock clock) { _reports = reports; _clock = clock; }

    private (DateTime from, DateTime to) Defaults(DateTime? from, DateTime? to)
    {
        var today = _clock.Now.Date;
        return (from ?? today.AddDays(-30), to ?? today);
    }

    [HttpGet]
    public IActionResult Revenue(DateTime? from, DateTime? to)
    {
        var (f, t) = Defaults(from, to);
        var model = new RevenueViewModel { From = f, To = t };
        try { model.Report = _reports.Revenue(User.ToActor(), f, t); }
        catch (BusinessRuleException ex) { ViewData["Error"] = ex.Message; }
        return View(model);
    }

    [HttpGet]
    public IActionResult Utilization(DateTime? from, DateTime? to)
    {
        var (f, t) = Defaults(from, to);
        var model = new UtilizationViewModel { From = f, To = t };
        try { model.Report = _reports.Utilization(User.ToActor(), f, t); }
        catch (BusinessRuleException ex) { ViewData["Error"] = ex.Message; }
        return View(model);
    }
}
