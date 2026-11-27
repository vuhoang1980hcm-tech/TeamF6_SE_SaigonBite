using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Core.Orders;
using SaigonBite.Core.Payments;
using SaigonBite.Core.Pricing;
using SaigonBite.Core.Shared;
using SaigonBite.Data;
using SaigonBite.Data.Services;

// Decimal inputs such as "4.2" km must parse the same way on every PC, whatever its regional settings.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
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

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/Denied"; });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
    DataSeeder.Seed(db);
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();
