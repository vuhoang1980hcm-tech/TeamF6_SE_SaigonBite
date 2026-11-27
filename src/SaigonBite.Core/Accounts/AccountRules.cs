namespace SaigonBite.Core.Accounts;

using System.Text.RegularExpressions;
using SaigonBite.Core.Shared;

/// <summary>Validation of registration data (FR1, FR2, BR18).</summary>
public static class AccountRules
{
    /// <summary>A-11: the simulated OTP / email code is a fixed 6-digit code shown on screen in the demo.</summary>
    public const string SimulatedCode = "123456";
    public const int MinPasswordLength = 8;

    private static readonly Regex Phone = new(@"^0[35789][0-9]{8}$");
    private static readonly Regex Passport = new(@"^[A-Za-z0-9]{6,9}$");
    private static readonly Regex Email = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$");

    public static void ValidateName(string? name, string rule)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException(rule, "Full name is required.");
    }

    public static void ValidatePhone(string? v)
    {
        if (v is null || !Phone.IsMatch(v.Trim()))
            throw new BusinessRuleException("FR1", "Phone number must have 10 digits and start with 03, 05, 07, 08 or 09.");
    }

    public static void ValidatePassport(string? v)
    {
        if (v is null || !Passport.IsMatch(v.Trim()))
            throw new BusinessRuleException("FR2", "Passport number must be 6 to 9 letters or digits.");
    }

    public static void ValidateEmail(string? v)
    {
        if (v is null || !Email.IsMatch(v.Trim()))
            throw new BusinessRuleException("FR2", "Please enter a valid email address.");
    }

    public static void ValidatePassword(string? v, string rule)
    {
        if (v is null || v.Length < MinPasswordLength)
            throw new BusinessRuleException(rule, "Password must be at least 8 characters.");
    }

    public static void ValidateCode(string? v, string rule)
    {
        if (v?.Trim() != SimulatedCode)
            throw new BusinessRuleException(rule, "The verification code is wrong.");
    }
}
