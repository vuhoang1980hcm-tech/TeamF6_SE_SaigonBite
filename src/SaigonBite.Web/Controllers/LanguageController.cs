using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;

namespace SaigonBite.Web.Controllers;

/// <summary>
/// NFR3 language toggle. Only the UI culture changes ("vi"); the number culture stays en-US so that a value
/// such as "4.2" km always parses the same way.
/// </summary>
public class LanguageController : Controller
{
    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string lang, string? returnUrl)
    {
        var ui = lang == "vi" ? "vi" : "en";
        Response.Cookies.Append(
            CookieRequestCultureProvider.DefaultCookieName,
            CookieRequestCultureProvider.MakeCookieValue(new RequestCulture("en-US", ui)),
            new CookieOptions { Expires = DateTimeOffset.UtcNow.AddYears(1), IsEssential = true, SameSite = SameSiteMode.Lax });
        return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "/");
    }
}
