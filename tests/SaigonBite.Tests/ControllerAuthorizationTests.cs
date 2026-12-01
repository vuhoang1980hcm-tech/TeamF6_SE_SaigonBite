using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Web.Controllers;
using Xunit;

namespace SaigonBite.Tests;

/// <summary>FR3: each page group is limited to its role. The services re-check the role too, these tests guard the UI layer. T-144 and up.</summary>
public class ControllerAuthorizationTests
{
    private static string? RolesOf(Type controller) =>
        controller.GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>().FirstOrDefault()?.Roles;

    [Theory]
    [InlineData(typeof(AdminController), "Admin")]
    [InlineData(typeof(OrdersAdminController), "Admin")]
    [InlineData(typeof(UsersController), "Admin")]
    [InlineData(typeof(MenuAdminController), "Admin")]
    [InlineData(typeof(VouchersController), "Admin")]
    [InlineData(typeof(ReportsController), "Admin")]
    [InlineData(typeof(KitchenController), "KitchenStaff")]
    [InlineData(typeof(ShipperController), "Shipper")]
    [InlineData(typeof(OrderController), "Customer")]
    public void T144_FR3_Controller_Is_Limited_To_Its_Role(Type controller, string role)
        => Assert.Equal(role, RolesOf(controller));

    [Theory]
    [InlineData(typeof(AccountController))]
    [InlineData(typeof(HomeController))]
    [InlineData(typeof(LanguageController))]
    public void T145_FR3_Login_Home_And_Language_Pages_Stay_Open_To_Everyone(Type controller)
        => Assert.Null(RolesOf(controller));

    [Fact]
    public void T146_FR3_Every_Post_Action_In_The_Site_Checks_The_Antiforgery_Token()
    {
        var missing = typeof(HomeController).Assembly.GetTypes()
            .Where(t => typeof(Controller).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods().Where(m => m.DeclaringType == t))
            .Where(m => m.GetCustomAttributes(typeof(HttpPostAttribute), true).Any())
            .Where(m => !m.GetCustomAttributes(typeof(ValidateAntiForgeryTokenAttribute), true).Any()
                     && !m.DeclaringType!.GetCustomAttributes(typeof(AutoValidateAntiforgeryTokenAttribute), true).Any())
            .Select(m => m.DeclaringType!.Name + "." + m.Name)
            .ToList();

        Assert.True(missing.Count == 0, "POST actions without an antiforgery check: " + string.Join(", ", missing));
    }
}
