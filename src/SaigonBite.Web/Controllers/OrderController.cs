using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>UC1 pages. Pricing and payment rules live in OrderService, never here (NFR2).</summary>
[Authorize(Roles = "Customer")]
public class OrderController : Controller
{
    private readonly OrderService _orders;
    private readonly MenuService _menu;
    public OrderController(OrderService orders, MenuService menu) { _orders = orders; _menu = menu; }

    private static OrderRequest ToRequest(CheckoutViewModel m) =>
        new(m.HubId,
            m.Qty.Where(kv => kv.Value > 0).Select(kv => new OrderLineRequest(kv.Key, kv.Value)).ToList(),
            m.Address, m.DistanceKm, m.VoucherCode, m.PaymentMethod);

    private IActionResult RenderCheckout(CheckoutViewModel m, string? placeError)
    {
        try
        {
            m.Preview = _orders.Preview(User.ToActor(), ToRequest(m));
            m.Error = placeError;
        }
        catch (BusinessRuleException ex) { m.Preview = null; m.Error = ex.Message; }
        return View("Checkout", m);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Checkout(CheckoutViewModel m) => RenderCheckout(m, null);

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Place(CheckoutViewModel m)
    {
        try
        {
            var order = _orders.PlaceOrder(User.ToActor(), ToRequest(m));
            TempData["Ok"] = $"Order {order.Number} placed.";
            return RedirectToAction(nameof(Track), new { id = order.Id });
        }
        catch (BusinessRuleException ex) { return RenderCheckout(m, ex.Message); }
    }

    public IActionResult Track(int id)
    {
        try { return View(_orders.GetOrderFor(User.ToActor(), id)); }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(MyOrders)); }
    }

    public IActionResult MyOrders() => View(_orders.ListForCustomer(User.ToActor()));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        try { _orders.CancelOrder(User.ToActor(), id); TempData["Ok"] = "Order cancelled."; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Track), new { id });
    }

    [HttpGet]
    public IActionResult Edit(int id)
    {
        try
        {
            var order = _orders.GetOrderFor(User.ToActor(), id);
            if (order.Status != OrderStatus.Placed)
            {
                TempData["Error"] = "An order can only be edited while it is Placed.";
                return RedirectToAction(nameof(Track), new { id });
            }
            return View(new EditOrderViewModel
            {
                Order = order,
                Menu = _menu.GetMenuForHub(order.HubId),
                Qty = order.Lines.GroupBy(l => l.MenuItemId).ToDictionary(g => g.Key, g => g.Sum(l => l.Quantity))
            });
        }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(MyOrders)); }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Edit(int id, Dictionary<int, int> qty, bool removeVoucher)
    {
        try
        {
            var lines = qty.Where(kv => kv.Value > 0).Select(kv => new OrderLineRequest(kv.Key, kv.Value)).ToList();
            _orders.EditOrder(User.ToActor(), id, lines, removeVoucher);
            TempData["Ok"] = "Order updated.";
            return RedirectToAction(nameof(Track), new { id });
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Edit), new { id });
        }
    }
}
