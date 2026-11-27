using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using SaigonBite.Core.Accounts;
using SaigonBite.Data;
using SaigonBite.Data.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// Business layer (controllers only call these, never the database directly)
builder.Services.AddSingleton<AuthorizationService>();
builder.Services.AddScoped<HubLoadService>();
builder.Services.AddScoped<HubService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<MenuService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath = "/Account/Login"; o.AccessDeniedPath = "/Account/Denied"; });

var app = builder.Build();

// Apply EF migrations and load the demo data on start-up.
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
