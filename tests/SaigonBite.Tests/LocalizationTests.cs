using System.Globalization;
using System.Resources;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SaigonBite.Web;
using SaigonBite.Web.Controllers;
using SaigonBite.Web.Models;
using Xunit;

namespace SaigonBite.Tests;

/// <summary>NFR3: English / Vietnamese. T-134 and up.</summary>
public class LocalizationTests
{
    private static readonly CultureInfo Vi = new("vi");
    private static readonly CultureInfo En = new("en");

    private static MessageTranslator Translator()
    {
        var factory = new ResourceManagerStringLocalizerFactory(
            Options.Create(new LocalizationOptions { ResourcesPath = "Resources" }), NullLoggerFactory.Instance);
        return new MessageTranslator(new StringLocalizer<SharedResource>(factory));
    }

    /// <summary>Runs the action with the given UI culture and restores the old one afterwards.</summary>
    private static T With<T>(CultureInfo ui, Func<T> action)
    {
        var old = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = ui;
        try { return action(); } finally { CultureInfo.CurrentUICulture = old; }
    }

    [Fact]
    public void T134_NFR3_A_Business_Message_Is_Shown_In_Vietnamese()
        => Assert.Equal("Đã hủy đơn hàng.", With(Vi, () => Translator().Translate("Order cancelled.")));

    [Fact]
    public void T135_NFR3_The_Rule_Prefix_Is_Kept_And_The_Text_Is_Translated()
        => Assert.Equal("[BR1] Tạm tính món ăn phải từ 50.000 VND trở lên.",
            With(Vi, () => Translator().Translate("[BR1] Item subtotal must be at least 50,000 VND.")));

    [Fact]
    public void T136_NFR3_A_Message_With_A_Value_Is_Translated_And_Keeps_The_Value()
        => Assert.Equal("Đã đặt đơn SB1007.", With(Vi, () => Translator().Translate("Order SB1007 placed.")));

    [Fact]
    public void T137_NFR3_Status_Names_Inside_A_Message_Are_Translated_Too()
        => Assert.Equal("Không được phép chuyển từ Đã đặt sang Đã giao.",
            With(Vi, () => Translator().Translate("Transition Placed to Delivered is not allowed.")));

    [Fact]
    public void T138_NFR3_Unknown_Text_Is_Shown_Unchanged()
        => Assert.Equal("Customer unreachable", With(Vi, () => Translator().Translate("Customer unreachable")));

    [Fact]
    public void T139_NFR3_English_Stays_English_And_Empty_Input_Gives_Empty_Text()
    {
        Assert.Equal("Order cancelled.", With(En, () => Translator().Translate("Order cancelled.")));
        Assert.Equal("", Translator().Translate(null));
        Assert.Equal("", Translator().Translate(""));
    }

    [Fact]
    public void T140_NFR3_Every_English_Text_Has_A_Vietnamese_Entry()
    {
        var rm = new ResourceManager("SaigonBite.Web.Resources.SharedResource", typeof(SharedResource).Assembly);
        var english = rm.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        var vietnamese = rm.GetResourceSet(Vi, true, false);

        Assert.NotNull(vietnamese);
        var missing = new List<string>();
        foreach (System.Collections.DictionaryEntry e in english)
            if (string.IsNullOrWhiteSpace(rm.GetString((string)e.Key, Vi)) || vietnamese!.GetString((string)e.Key) is null)
                missing.Add((string)e.Key);
        Assert.True(missing.Count == 0, "No Vietnamese entry for: " + string.Join(" | ", missing));
    }

    // ---------------- language switch

    private static (LanguageController controller, DefaultHttpContext http) NewController()
    {
        var http = new DefaultHttpContext();
        var controller = new LanguageController
        {
            ControllerContext = new ControllerContext { HttpContext = http },
            Url = new UrlHelper(new ActionContext(http, new RouteData(), new ActionDescriptor()))
        };
        return (controller, http);
    }

    private static ProviderCultureResult CookieOf(DefaultHttpContext http)
    {
        var header = http.Response.Headers["Set-Cookie"].ToString();
        var prefix = CookieRequestCultureProvider.DefaultCookieName + "=";
        var raw = header[(header.IndexOf(prefix, StringComparison.Ordinal) + prefix.Length)..].Split(';')[0];
        return CookieRequestCultureProvider.ParseCookieValue(Uri.UnescapeDataString(raw))!;
    }

    [Fact]
    public void T141_NFR3_Choosing_Vietnamese_Sets_Number_Culture_En_Us_And_UI_Culture_Vi()
    {
        var (c, http) = NewController();

        var result = Assert.IsType<LocalRedirectResult>(c.SetLanguage("vi", "/Order/MyOrders"));

        var cookie = CookieOf(http);
        Assert.Equal("en-US", cookie.Cultures[0].Value);       // "4.2" km keeps parsing with a decimal point
        Assert.Equal("vi", cookie.UICultures[0].Value);
        Assert.Equal("/Order/MyOrders", result.Url);
    }

    [Fact]
    public void T142_NFR3_An_Unknown_Language_Falls_Back_To_English()
    {
        var (c, http) = NewController();

        c.SetLanguage("fr", "/");

        var cookie = CookieOf(http);
        Assert.Equal("en-US", cookie.Cultures[0].Value);
        Assert.Equal("en", cookie.UICultures[0].Value);
    }

    [Theory]
    [InlineData("https://evil.example/phish")]
    [InlineData("//evil.example")]
    [InlineData(null)]
    public void T143_NFR3_A_Return_Address_Outside_The_Site_Is_Replaced_By_The_Home_Page(string? returnUrl)
    {
        var (c, _) = NewController();

        var result = Assert.IsType<LocalRedirectResult>(c.SetLanguage("vi", returnUrl));

        Assert.Equal("/", result.Url);
    }
}
