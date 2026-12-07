using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace SaigonBite.Web.Infrastructure;

/// <summary>
/// Lets several people be logged in at once in different tabs of the same browser.
/// Browsers share cookies between tabs, so one auth cookie means "last login wins".
/// wwwroot/js/tab-session.js gives every tab an id (kept in sessionStorage, which IS per tab)
/// and publishes it in the "sb_tab" cookie whenever that tab is used. This manager stores the
/// auth ticket under "&lt;cookie name&gt;.&lt;tabId&gt;", so each tab reads and writes its own login.
/// </summary>
public sealed class TabScopedCookieManager : ICookieManager
{
    public const string TabCookieName = "sb_tab";
    private static readonly Regex ValidTabId = new("^[A-Za-z0-9]{8,64}$", RegexOptions.Compiled);

    private readonly ChunkingCookieManager _inner = new();

    private static string Scoped(HttpContext context, string key)
    {
        var tab = context.Request.Cookies[TabCookieName];
        return tab is not null && ValidTabId.IsMatch(tab) ? $"{key}.{tab}" : key;
    }

    public string? GetRequestCookie(HttpContext context, string key) =>
        _inner.GetRequestCookie(context, Scoped(context, key));

    public void AppendResponseCookie(HttpContext context, string key, string? value, CookieOptions options) =>
        _inner.AppendResponseCookie(context, Scoped(context, key), value, options);

    public void DeleteCookie(HttpContext context, string key, CookieOptions options) =>
        _inner.DeleteCookie(context, Scoped(context, key), options);
}
