using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Data;

namespace SaigonBite.Web.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    public AccountController(AppDbContext db) => _db = db;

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
        return user.Role == Role.Admin ? RedirectToAction("Hubs", "Admin") : RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    public IActionResult Denied() => View();
}
