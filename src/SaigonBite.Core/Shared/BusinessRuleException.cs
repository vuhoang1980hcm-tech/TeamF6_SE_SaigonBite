namespace SaigonBite.Core.Shared;

/// <summary>Thrown by the business layer when a rule (BRx / FRx / A-xx) is broken.</summary>
public class BusinessRuleException : Exception
{
    public string Rule { get; }
    public BusinessRuleException(string rule, string message) : base($"[{rule}] {message}") => Rule = rule;
}

/// <summary>Injectable clock. All times are Vietnam time (UTC+7), see A-05.</summary>
public interface IClock { DateTime Now { get; } }

public sealed class VietnamClock : IClock
{
    public DateTime Now => DateTime.SpecifyKind(DateTime.UtcNow.AddHours(7), DateTimeKind.Unspecified);
}
