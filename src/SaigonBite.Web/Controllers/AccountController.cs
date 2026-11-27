using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;
using SaigonBite.Data;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    private readonly AccountService _accounts;
    public AccountController(AppDbContext db, AccountService accounts) { _db = db; _accounts = accounts; }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string? identifier, string? password, string? returnUrl = null)
    {
        var id = identifier?.Trim() ?? "";
        var user = _db.Users.FirstOrDefault(u => u.Identifier == id);

        // Same message for every failure so the form does not reveal which accounts exist.
        if (user is null || !user.IsActive || !PasswordHasher.Verify(password ?? "", user.PasswordHash))
        {
            ViewBag.Error = "Wrong login or password, or the account is deactivated.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
        };
        if (user is HubStaff { HubId: int hubId }) claims.Add(new Claim("HubId", hubId.ToString()));

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return Redirect(returnUrl);
        return user.Role switch
        {
            Role.Admin => RedirectToAction("Hubs", "Admin"),
            Role.KitchenStaff => RedirectToAction("Index", "Kitchen"),
            Role.Shipper => RedirectToAction("Index", "Shipper"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied() => View();

    // ---------------- Registration (UC3, FR1, FR2)
    [HttpGet]
    public IActionResult Register(string tab = "local") => View(new RegisterPageModel { Tab = tab });

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RegisterLocal(LocalRegisterForm form)
    {
        try
        {
            _accounts.RegisterLocal(form.FullName, form.Phone, form.Password, form.Code);
            TempData["Ok"] = "Account created. You can log in now.";
            return RedirectToAction(nameof(Login));
        }
        catch (BusinessRuleException ex)
        {
            ViewData["Error"] = ex.Message;
            form.Password = null;
            return View("Register", new RegisterPageModel { Local = form, Tab = "local" });
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult RegisterTourist(TouristRegisterForm form)
    {
        try
        {
            _accounts.RegisterTourist(form.FullName, form.Passport, form.Nationality, form.Email, form.Password, form.Code, form.Hotel, form.Room);
            TempData["Ok"] = "Account created. You can log in with your passport number.";
            return RedirectToAction(nameof(Login));
        }
        catch (BusinessRuleException ex)
        {
            ViewData["Error"] = ex.Message;
            form.Password = null;
            return View("Register", new RegisterPageModel { Tourist = form, Tab = "tourist" });
        }
    }
}
