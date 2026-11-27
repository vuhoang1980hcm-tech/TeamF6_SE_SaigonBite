using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;
using SaigonBite.Data.Services;
using SaigonBite.Web.Models;

namespace SaigonBite.Web.Controllers;

/// <summary>Admin orders: cancel a Confirmed order and assign a shipper to a Ready order (UC6).</summary>
[Authorize(Roles = "Admin")]
public class OrdersAdminController : Controller
{
    private readonly OrderService _orders;
    private readonly FulfilmentService _fulfil;
    public OrdersAdminController(OrderService orders, FulfilmentService fulfil) { _orders = orders; _fulfil = fulfil; }

    public IActionResult Index() => View(new AdminOrdersModel
    {
        Orders = _orders.ListRecent(User.ToActor()),
        Shippers = _fulfil.ListShippers(User.ToActor())
    });

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Cancel(int id)
    {
        try { _orders.CancelOrder(User.ToActor(), id); TempData["Ok"] = "Order cancelled."; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Assign(int id, int shipperId)
    {
        try { _fulfil.AssignShipper(User.ToActor(), id, shipperId); TempData["Ok"] = "Shipper assigned."; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>UC3 Admin side: create, view, edit and deactivate accounts (FR4).</summary>
[Authorize(Roles = "Admin")]
public class UsersController : Controller
{
    private readonly AccountService _accounts;
    private readonly HubService _hubs;
    public UsersController(AccountService accounts, HubService hubs) { _accounts = accounts; _hubs = hubs; }

    private UsersPageModel Build(UserForm form) =>
        new() { Users = _accounts.ListUsers(User.ToActor()), Hubs = _hubs.ListAll(User.ToActor()), Form = form };

    [HttpGet]
    public IActionResult Index(int? editId)
    {
        var form = new UserForm();
        if (editId is int id)
        {
            var u = _accounts.ListUsers(User.ToActor()).FirstOrDefault(x => x.Id == id);
            if (u is not null)
                form = new UserForm { Id = u.Id, FullName = u.FullName, Identifier = u.Identifier, Role = u.Role.ToString(), HubId = u.HubId };
        }
        return View(Build(form));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Save(UserForm form)
    {
        try
        {
            var actor = User.ToActor();
            if (form.Id is int id) _accounts.UpdateStaff(actor, id, form.FullName, form.HubId);
            else
            {
                if (!Enum.TryParse<Role>(form.Role, out var role)) throw new BusinessRuleException("FR4", "Choose a role.");
                _accounts.CreateStaff(actor, role, form.FullName, form.Identifier, form.Password, form.HubId);
            }
            TempData["Ok"] = "Account saved.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ViewData["Error"] = ex.Message;
            form.Password = null;
            return View("Index", Build(form));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Deactivate(int id)
    {
        try { _accounts.Deactivate(User.ToActor(), id); TempData["Ok"] = "Account deactivated."; }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Reactivate(int id)
    {
        _accounts.Reactivate(User.ToActor(), id);
        TempData["Ok"] = "Account reactivated.";
        return RedirectToAction(nameof(Index));
    }
}

/// <summary>UC4: brands and menu items.</summary>
[Authorize(Roles = "Admin")]
public class MenuAdminController : Controller
{
    private readonly MenuAdminService _menu;
    public MenuAdminController(MenuAdminService menu) => _menu = menu;

    private MenuPageModel Build(BrandForm? brand = null, ItemForm? item = null) =>
        new() { Brands = _menu.List(User.ToActor()), BrandForm = brand ?? new BrandForm(), ItemForm = item ?? new ItemForm() };

    [HttpGet]
    public IActionResult Index(int? editBrand, int? editItem)
    {
        var page = Build();
        if (editBrand is int b && page.Brands.FirstOrDefault(x => x.Id == b) is { } brand)
            page.BrandForm = new BrandForm { Id = brand.Id, Name = brand.Name, Category = brand.Category };
        if (editItem is int i)
            foreach (var br in page.Brands)
                if (br.Items.FirstOrDefault(x => x.Id == i) is { } it)
                    page.ItemForm = new ItemForm { Id = it.Id, BrandId = br.Id, Name = it.Name, Description = it.Description, Price = it.Price.ToString("0") };
        return View(page);
    }

    private IActionResult Run(Action action, string ok, Func<MenuPageModel>? onError = null)
    {
        try { action(); TempData["Ok"] = ok; return RedirectToAction(nameof(Index)); }
        catch (BusinessRuleException ex)
        {
            if (onError is null) { TempData["Error"] = ex.Message; return RedirectToAction(nameof(Index)); }
            ViewData["Error"] = ex.Message;
            return View("Index", onError());
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveBrand(BrandForm form) =>
        Run(() => _menu.SaveBrand(User.ToActor(), form.Id, form.Name, form.Category), "Brand saved.", () => Build(form, null));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SaveItem(ItemForm form) =>
        Run(() => _menu.SaveItem(User.ToActor(), form.Id, form.BrandId, form.Name, form.Description, form.Price), "Menu item saved.", () => Build(null, form));

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult BrandActive(int id, bool active) => Run(() => _menu.SetBrandActive(User.ToActor(), id, active), "Brand updated.");

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ItemActive(int id, bool active) => Run(() => _menu.SetItemActive(User.ToActor(), id, active), "Item updated.");

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult ItemAvailable(int id, bool available) => Run(() => _menu.SetItemAvailable(User.ToActor(), id, available), "Availability updated.");
}

/// <summary>UC5: vouchers.</summary>
[Authorize(Roles = "Admin")]
public class VouchersController : Controller
{
    private readonly VoucherService _vouchers;
    public VouchersController(VoucherService vouchers) => _vouchers = vouchers;

    private VouchersPageModel Build(VoucherForm form) => new() { Vouchers = _vouchers.List(User.ToActor()), Form = form };

    [HttpGet]
    public IActionResult Index(int? editId)
    {
        var form = new VoucherForm();
        if (editId is int id && _vouchers.List(User.ToActor()).FirstOrDefault(v => v.Id == id) is { } v)
            form = new VoucherForm { Id = v.Id, Code = v.Code, Type = v.Type, Value = v.Value, MaxDiscount = v.MaxDiscount,
                                     MinSubtotal = v.MinSubtotal, ValidFrom = v.ValidFrom, ValidTo = v.ValidTo };
        return View(Build(form));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult Save(VoucherForm form)
    {
        if (!ModelState.IsValid)
        {
            ViewData["Error"] = "Please check the numbers and dates you entered.";
            return View("Index", Build(form));
        }
        try
        {
            _vouchers.Save(User.ToActor(), new VoucherInput(form.Id, form.Code, form.Type, form.Value, form.MaxDiscount,
                                                            form.MinSubtotal, form.ValidFrom, form.ValidTo));
            TempData["Ok"] = "Voucher saved.";
            return RedirectToAction(nameof(Index));
        }
        catch (BusinessRuleException ex)
        {
            ViewData["Error"] = ex.Message;
            return View("Index", Build(form));
        }
    }

    [HttpPost, ValidateAntiForgeryToken]
    public IActionResult SetActive(int id, bool active)
    {
        _vouchers.SetActive(User.ToActor(), id, active);
        TempData["Ok"] = active ? "Voucher activated." : "Voucher deactivated.";
        return RedirectToAction(nameof(Index));
    }
}
