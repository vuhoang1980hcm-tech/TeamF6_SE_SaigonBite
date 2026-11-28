using System.Text.RegularExpressions;
using Microsoft.Extensions.Localization;

namespace SaigonBite.Web.Models;

/// <summary>
/// NFR3: business messages (BusinessRuleException texts, TempData "Ok"/"Error", payment and voucher messages) are
/// plain English text from the business layer. This class maps them to resource keys at display time, so the
/// Core and Data layers stay free of UI language. The "[BR1]" rule prefix is kept as it is.
/// </summary>
public sealed class MessageTranslator
{
    private readonly IStringLocalizer<SharedResource> _l;
    public MessageTranslator(IStringLocalizer<SharedResource> l) => _l = l;

    // Messages that carry values. The English key holds {0}, {1}... and is turned into a regex once.
    private static readonly string[] TemplateKeys =
    {
        "Order {0} placed.",
        "Role {0} is not allowed to perform this function (403).",
        "Transition {0} to {1} is not allowed.",
        "Unknown payment method '{0}'.",
        "{0} is not offered to this customer group.",
        "{0} may not change an order from {1} to {2}."
    };

    private static readonly (Regex Pattern, string Key)[] Templates = TemplateKeys
        .Select(k => (new Regex("^" + Regex.Escape(k)
            .Replace(@"\{0}", "(.+?)").Replace(@"\{1}", "(.+?)").Replace(@"\{2}", "(.+?)") + "$", RegexOptions.Singleline), k))
        .ToArray();

    private static readonly Regex RulePrefix = new(@"^(\[[^\]]+\]\s)(.*)$", RegexOptions.Singleline);

    public string Translate(string? message)
    {
        if (string.IsNullOrEmpty(message)) return "";
        var prefix = "";
        var body = message;
        var m = RulePrefix.Match(message);
        if (m.Success) { prefix = m.Groups[1].Value; body = m.Groups[2].Value; }

        var exact = _l[body];
        if (!exact.ResourceNotFound) return prefix + exact.Value;

        foreach (var (pattern, key) in Templates)
        {
            var t = pattern.Match(body);
            if (!t.Success) continue;
            var args = t.Groups.Cast<Group>().Skip(1).Select(g => (object)Arg(g.Value)).ToArray();
            return prefix + _l[key, args].Value;
        }
        return message;   // unknown text (for example user input) is shown as it is
    }

    /// <summary>Order statuses, roles and similar words inside a message are translated too.</summary>
    private string Arg(string value)
    {
        var s = _l[value];
        return s.ResourceNotFound ? value : s.Value;
    }
}
