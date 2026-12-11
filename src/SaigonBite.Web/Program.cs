using System.Globalization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;
using SaigonBite.Data;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;
using SaigonBite.Web.Infrastructure;

// Decimal inputs such as "4.2" km must parse the same way on every PC, whatever its regional settings.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

// NFR3: English / Vietnamese. Resources/SharedResource.resx (English) and SharedResource.vi.resx (Vietnamese).
builder.Services.AddLocalization(o => o.ResourcesPath = "Resources");
builder.Services.AddControllersWithViews().AddViewLocalization();
builder.Services.AddScoped<MessageTranslator>();
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// ---- Business layer. Controllers only call these services (NFR2).
builder.Services.AddSingleton<AuthorizationService>();
builder.Services.AddSingleton<IClock, VietnamClock>();
builder.Services.AddSingleton<IPricingService, PricingService>();
builder.Services.AddSingleton<OrderStateMachine>();

// ---- Payment Strategy (FR19, NFR2): a new payment method = one new class + one line here.
builder.Services.AddSingleton<IPaymentGateway, MockPaymentGateway>();
builder.Services.AddSingleton<IPaymentMethod, MoMoPayment>();
builder.Services.AddSingleton<IPaymentMethod, VnPayPayment>();
builder.Services.AddSingleton<IPaymentMethod, ApplePayPayment>();
builder.Services.AddSingleton<IPaymentMethod, PayPalPayment>();
builder.Services.AddSingleton<IPaymentMethod, CashOnDeliveryPayment>();
builder.Services.AddSingleton<PaymentMethodRegistry>();

builder.Services.AddScoped<HubLoadService>();
builder.Services.AddScoped<HubService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<MenuService>();
builder.Services.AddScoped<OrderService>();
builder.Services.AddScoped<FulfilmentService>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<MenuAdminService>();
builder.Services.AddScoped<VoucherService>();
builder.Services.AddScoped<ReportService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o =>
    {
        o.LoginPath = "/Account/Login";
        o.AccessDeniedPath = "/Account/Denied";
        // One login per browser tab instead of one per browser (see TabScopedCookieManager).
        o.CookieManager = new TabScopedCookieManager();
    });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    DataSeeder.Seed(db);
}

app.UseStaticFiles();

// Number culture stays en-US (decimal point "4.2"); only the UI culture switches to vi. Cookie provider only.
var enUs = new CultureInfo("en-US");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(enUs, new CultureInfo("en")),
    SupportedCultures = new List<CultureInfo> { enUs },
    SupportedUICultures = new List<CultureInfo> { new("en"), new("vi") },
    RequestCultureProviders = new List<IRequestCultureProvider> { new CookieRequestCultureProvider() }
});

app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
