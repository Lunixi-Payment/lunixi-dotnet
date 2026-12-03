using System.Collections;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// A per-field value check of the wallet customer session and wallet portal routes (the gateway DTO rules), applied to the
/// fields that are present before anything is sent. Lengths are UTF-16 code units, as the gateway counts. A value that the
/// gateway trims is checked and sent trimmed.
/// </summary>
internal sealed class WalletFieldRule
{
    /// <summary>The text must match (an end-anchored expression).</summary>
    internal Regex? Pattern { get; init; }
    internal int? Min { get; init; }
    internal int? Max { get; init; }
    internal bool Trim { get; init; }
    internal IReadOnlyList<string>? OneOf { get; init; }
    /// <summary>An integer (a .NET integer or digit text) within the range, sent as a number.</summary>
    internal (long Min, long? Max)? Integer { get; init; }
    /// <summary>A list of strings (or comma-separated text) of at most <c>Max</c> values, sent comma-separated.</summary>
    internal (int Max, Regex Pattern)? List { get; init; }
    /// <summary>The <c>clientLabel</c> format, checked by Unicode code point.</summary>
    internal bool ClientLabel { get; init; }
}

/// <summary>Applies <see cref="WalletFieldRule"/>s. Errors name the field, never its value (passwords and codes included).</summary>
internal static class WalletFieldRules
{
    /// <summary>The body with every present ruled field checked and replaced by the value to send.</summary>
    internal static JsonObject Body(string label, IReadOnlyDictionary<string, WalletFieldRule>? rules, JsonObject body)
    {
        if (rules is null) return body;
        foreach (var (field, rule) in rules)
        {
            if (!body.TryGetPropertyValue(field, out var node) || node is null) continue;
            body[field] = Node($"{label}.{field}", rule, node);
        }
        return body;
    }

    /// <summary>
    /// The filters of a route: an unknown filter is refused, the <see cref="LunixiRoute.RequiredQuery"/> parameters must be
    /// present and the rules are applied. Empty values are left out.
    /// </summary>
    internal static Dictionary<string, object?> Query(string label, LunixiRoute route, IReadOnlyDictionary<string, WalletFieldRule>? rules,
        IReadOnlyDictionary<string, object?>? filters)
    {
        var picked = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (filters is not null)
        {
            var unknown = filters.Where(pair => pair.Value is not null && !route.Query.Contains(pair.Key)).Select(pair => pair.Key).ToArray();
            if (unknown.Length > 0)
                throw new LunixiConfigurationException($"{label} does not accept the filter(s) {string.Join(", ", unknown)}.");
            foreach (var (key, value) in filters)
            {
                if (value is null || value is "" || (value is IEnumerable list and not string && !list.Cast<object?>().Any())) continue;
                picked[key] = value;
            }
        }
        var missing = route.RequiredQuery.Where(key => !picked.ContainsKey(key)).ToArray();
        if (missing.Length > 0) throw new LunixiConfigurationException($"{label} requires {string.Join(", ", missing)}.");
        if (rules is null) return picked;
        foreach (var (field, rule) in rules)
            if (picked.TryGetValue(field, out var value) && value is not null) picked[field] = Value($"{label}.{field}", rule, value);
        return picked;
    }

    private static JsonNode Node(string label, WalletFieldRule rule, JsonNode node)
    {
        if (rule.Integer is { } range)
        {
            long? number = null;
            if (node is JsonValue value)
            {
                if (value.TryGetValue<long>(out var integer)) number = integer;
                else if (value.TryGetValue<int>(out var small)) number = small;
                else if (value.TryGetValue<string>(out var text)) number = Digits(text);
            }
            return JsonValue.Create(CheckInteger(label, range, number));
        }
        if (rule.List is { } listRule)
        {
            IReadOnlyList<string>? items = node switch
            {
                JsonArray array when array.All(item => RouteRequest.Text(item) is not null) => array.Select(item => RouteRequest.Text(item)!).ToArray(),
                JsonValue text when RouteRequest.Text(text) is { } joined => joined.Split(','),
                _ => null,
            };
            return JsonValue.Create(CheckList(label, listRule, items))!;
        }
        var textValue = RouteRequest.Text(node) ?? throw new LunixiConfigurationException($"{label} must be a string.");
        return JsonValue.Create(CheckText(label, rule, textValue))!;
    }

    private static object Value(string label, WalletFieldRule rule, object value)
    {
        if (rule.Integer is { } range)
            return CheckInteger(label, range, value is string text ? Digits(text) : RouteRequest.Integer(value));
        if (rule.List is { } listRule)
        {
            IReadOnlyList<string>? items = value switch
            {
                string text => text.Split(','),
                IEnumerable<string> list => list.ToArray(),
                _ => null,
            };
            return CheckList(label, listRule, items);
        }
        if (value is not string textValue) throw new LunixiConfigurationException($"{label} must be a string.");
        return CheckText(label, rule, textValue);
    }

    private static long? Digits(string text)
        => text.Length is > 0 and <= 16 && text.All(c => c is >= '0' and <= '9') ? long.Parse(text, CultureInfo.InvariantCulture) : null;

    private static long CheckInteger(string label, (long Min, long? Max) range, long? number)
    {
        if (number is not { } value || value < range.Min || (range.Max is { } max && value > max) || value > Validation.MaxSafeInteger)
            throw new LunixiConfigurationException($"{label} must be an integer {range.Min}{(range.Max is { } upper ? "-" + upper.ToString(CultureInfo.InvariantCulture) : "")}.");
        return value;
    }

    private static string CheckList(string label, (int Max, Regex Pattern) rule, IReadOnlyList<string>? items)
    {
        if (items is null || items.Count == 0 || items.Count > rule.Max)
            throw new LunixiConfigurationException($"{label} must be a list of 1-{rule.Max} values.");
        if (items.Any(item => !rule.Pattern.IsMatch(item))) throw new LunixiConfigurationException($"{label} has an invalid value.");
        return string.Join(',', items);
    }

    private static string CheckText(string label, WalletFieldRule rule, string value)
    {
        var text = rule.Trim ? value.Trim() : value;
        if (rule.Min is { } min && text.Length < min) throw new LunixiConfigurationException($"{label} must be at least {min} characters.");
        if (rule.Max is { } max && text.Length > max) throw new LunixiConfigurationException($"{label} must be at most {max} characters.");
        if (rule.OneOf is { } allowed && !allowed.Contains(text))
            throw new LunixiConfigurationException($"{label} must be one of {string.Join(", ", allowed)}.");
        if (rule.Pattern is { } pattern && !pattern.IsMatch(text)) throw new LunixiConfigurationException($"{label} has an invalid format.");
        if (rule.ClientLabel && !ValidClientLabel(text)) throw new LunixiConfigurationException($"{label} has an invalid format.");
        return text;
    }

    /// <summary>
    /// <see cref="WalletCustomerSessionFormats.ClientLabelPattern"/> by Unicode code point: 2-64 code points, the first a letter
    /// or number, none of <c>&lt; &gt; { } "</c>, CR, LF or another control character.
    /// </summary>
    private static bool ValidClientLabel(string text)
    {
        var runes = text.EnumerateRunes().ToArray();
        if (runes.Length is < 2 or > 64) return false;
        var category = Rune.GetUnicodeCategory(runes[0]);
        if (category is not (UnicodeCategory.UppercaseLetter or UnicodeCategory.LowercaseLetter or UnicodeCategory.TitlecaseLetter
            or UnicodeCategory.ModifierLetter or UnicodeCategory.OtherLetter or UnicodeCategory.DecimalDigitNumber
            or UnicodeCategory.LetterNumber or UnicodeCategory.OtherNumber)) return false;
        return runes.Skip(1).All(rune => rune.Value > 0x1f && rune.Value != 0x7f && rune.Value is not (0x3c or 0x3e or 0x7b or 0x7d or 0x22));
    }

    /// <summary><c>X-Lunixi-End-User-Ip</c>: the end user's IP as you saw it (dotted IPv4 or IPv6 without a zone), a signal only.</summary>
    internal static string EndUserIp(string value)
    {
        var text = value.Trim();
        var valid = text.Contains(':', StringComparison.Ordinal)
            ? !text.Contains('%', StringComparison.Ordinal) && IPAddress.TryParse(text, out var v6) && v6.AddressFamily == AddressFamily.InterNetworkV6
            : DottedQuad.IsMatch(text) && IPAddress.TryParse(text, out var v4) && v4.AddressFamily == AddressFamily.InterNetwork;
        if (!valid) throw new LunixiConfigurationException("endUserIp must be an IPv4 or IPv6 address.");
        return text;
    }

    private static readonly Regex DottedQuad = new("^(?:(?:25[0-5]|2[0-4][0-9]|1[0-9]{2}|[1-9]?[0-9])\\.){3}(?:25[0-5]|2[0-4][0-9]|1[0-9]{2}|[1-9]?[0-9])\\z", RegexOptions.CultureInvariant);

    /// <summary>The route's own <c>Idempotency-Key</c> format, when it has one.</summary>
    internal static string Key(string label, string key, Regex? pattern)
    {
        if (pattern is not null && !pattern.IsMatch(key)) throw new LunixiConfigurationException($"Idempotency-Key for {label} has an invalid format.");
        return key;
    }
}
