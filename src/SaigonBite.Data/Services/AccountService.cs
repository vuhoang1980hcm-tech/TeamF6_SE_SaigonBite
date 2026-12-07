using SaigonBite.Core.Accounts;
using SaigonBite.Core.Domain;
using SaigonBite.Core.Shared;

namespace SaigonBite.Data.Services;

public sealed record UserRow(int Id, string FullName, string Identifier, Role Role, int? HubId, string? HubName, bool IsActive);

/// <summary>UC3: registration with validation, and Admin management of accounts (FR1-FR4, BR18).</summary>
public sealed class AccountService
{
    private readonly AppDbContext _db;
    private readonly AuthorizationService _auth;
    public AccountService(AppDbContext db, AuthorizationService auth) { _db = db; _auth = auth; }

    private void EnsureUnique(string identifier, string rule)
    {
        if (_db.Users.Any(u => u.Identifier == identifier))
            throw new BusinessRuleException(rule, "This phone number, passport number or username is already registered.");
    }

    public LocalCustomer RegisterLocal(string? fullName, string? phone, string? password, string? code)
    {
        AccountRules.ValidateName(fullName, "FR1");
        AccountRules.ValidatePhone(phone);
        AccountRules.ValidatePassword(password, "FR1");
        AccountRules.ValidateCode(code, "FR1");
        var id = phone!.Trim();
        EnsureUnique(id, "FR1");

        var user = new LocalCustomer { FullName = fullName!.Trim(), Identifier = id, PhoneNumber = id, PasswordHash = PasswordHasher.Hash(password!) };
        _db.Users.Add(user);
        _db.SaveChanges();
        return user;
    }

    public ForeignTourist RegisterTourist(string? fullName, string? passport, string? nationality, string? email,
        string? password, string? code, string? hotelName, string? roomNumber)
    {
        AccountRules.ValidateName(fullName, "FR2");
        AccountRules.ValidatePassport(passport);
        if (string.IsNullOrWhiteSpace(nationality)) throw new BusinessRuleException("FR2", "Nationality is required.");
        AccountRules.ValidateEmail(email);
        AccountRules.ValidatePassword(password, "FR2");
        AccountRules.ValidateCode(code, "FR2");
        var id = passport!.Trim();
        EnsureUnique(id, "FR2");

        var user = new ForeignTourist
        {
            FullName = fullName!.Trim(), Identifier = id, PassportNumber = id, Nationality = nationality.Trim(),
            Email = email!.Trim(), PasswordHash = PasswordHasher.Hash(password!),
            HotelName = string.IsNullOrWhiteSpace(hotelName) ? null : hotelName.Trim(),
            RoomNumber = string.IsNullOrWhiteSpace(roomNumber) ? null : roomNumber.Trim(),
            DefaultAddress = string.IsNullOrWhiteSpace(hotelName) ? null : $"{hotelName.Trim()}, room {roomNumber?.Trim()}"
        };
        _db.Users.Add(user);
        _db.SaveChanges();
        return user;
    }

    // ---------------- Admin (FR4)
    public IReadOnlyList<UserRow> ListUsers(Actor actor)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var hubs = _db.Hubs.ToDictionary(h => h.Id, h => h.Name);
        return _db.Users.OrderBy(u => u.Id).ToList().Select(u =>
        {
            int? hubId = (u as HubStaff)?.HubId;
            return new UserRow(u.Id, u.FullName, u.Identifier, u.Role, hubId, hubId is int h ? hubs.GetValueOrDefault(h) : null, u.IsActive);
        }).ToList();
    }

    public User CreateStaff(Actor actor, Role role, string? fullName, string? identifier, string? password, int? hubId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        AccountRules.ValidateName(fullName, "FR4");
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Trim().Length < 3 || identifier.Trim().Contains(' '))
            throw new BusinessRuleException("FR4", "Username must have at least 3 characters and no spaces.");
        AccountRules.ValidatePassword(password, "FR4");
        EnsureUnique(identifier.Trim(), "FR4");

        User user = role switch
        {
            Role.KitchenStaff => new KitchenStaff { HubId = RequireHub(hubId) },
            Role.Shipper => new Shipper { HubId = RequireHub(hubId) },
            Role.Admin => new Admin(),
            _ => throw new BusinessRuleException("FR4", "Only Kitchen Staff, Shipper and Admin accounts are created here.")
        };
        user.FullName = fullName!.Trim();
        user.Identifier = identifier.Trim();
        user.PasswordHash = PasswordHasher.Hash(password!);
        _db.Users.Add(user);
        _db.SaveChanges();
        if (user is Shipper { HubId: int newHub }) ShipperDispatch.AssignWaitingOrders(_db, newHub);
        return user;
    }

    private int RequireHub(int? hubId)
    {
        if (hubId is null || !_db.Hubs.Any(h => h.Id == hubId && h.IsActive))
            throw new BusinessRuleException("FR4", "Kitchen Staff and Shippers must be linked to an active hub.");
        return hubId.Value;
    }

    public void UpdateStaff(Actor actor, int userId, string? fullName, int? hubId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        AccountRules.ValidateName(fullName, "FR4");
        var user = _db.Users.Single(u => u.Id == userId);
        user.FullName = fullName!.Trim();
        if (user is HubStaff staff) staff.HubId = RequireHub(hubId);
        _db.SaveChanges();
        if (user is Shipper { IsActive: true, HubId: int movedHub }) ShipperDispatch.AssignWaitingOrders(_db, movedHub);
    }

    /// <summary>Soft delete. A deactivated user cannot log in; past orders keep their link (FR4). Open work blocks it (A-08).</summary>
    public void Deactivate(Actor actor, int userId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        if (userId == actor.UserId) throw new BusinessRuleException("A-08", "You cannot deactivate your own account.");
        var user = _db.Users.Single(u => u.Id == userId);

        if (user is Shipper &&
            _db.Orders.Any(o => o.AssignedShipperId == userId && (o.Status == OrderStatus.Ready || o.Status == OrderStatus.OutForDelivery)))
            throw new BusinessRuleException("A-08", "This shipper still has deliveries in progress.");

        if (user is KitchenStaff { HubId: int hubId } &&
            _db.Orders.Any(o => o.HubId == hubId && o.Status != OrderStatus.Delivered && o.Status != OrderStatus.Cancelled && o.Status != OrderStatus.Failed))
            throw new BusinessRuleException("A-08", "This hub still has open orders. Deactivate the kitchen account after they are completed.");

        user.IsActive = false;
        _db.SaveChanges();
    }

    public void Reactivate(Actor actor, int userId)
    {
        _auth.EnsureRole(actor, Role.Admin);
        var user = _db.Users.Single(u => u.Id == userId);
        user.IsActive = true;
        _db.SaveChanges();
        if (user is Shipper { HubId: int backHub }) ShipperDispatch.AssignWaitingOrders(_db, backHub);
    }
}
