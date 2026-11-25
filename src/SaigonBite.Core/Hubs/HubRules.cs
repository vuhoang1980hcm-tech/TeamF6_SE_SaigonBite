namespace SaigonBite.Core.Hubs;

using System.Globalization;
using SaigonBite.Core.Shared;

/// <summary>Validation rules for UC2 (FR5, BR8, BR12).</summary>
public static class HubRules
{
    /// <summary>Capacity must be a whole number of at least 1 (blank, text and decimals are refused).</summary>
    public static int ParseCapacity(string? input)
    {
        if (!int.TryParse(input?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) || value < 1)
            throw new BusinessRuleException("FR5", "Capacity must be a whole number of at least 1.");
        return value;
    }

    public static void ValidateBrandCount(int brandCount)
    {
        if (brandCount < 1) throw new BusinessRuleException("BR12", "A hub must operate at least one brand.");
    }

    public static void ValidateName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException("FR5", "Hub name is required.");
    }
}
