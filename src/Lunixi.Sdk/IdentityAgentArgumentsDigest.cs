using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunixi;

/// <summary>
/// The tool arguments digest of <see cref="IdentityAgentsClient.ArgumentsDigest"/>: <c>"sha256:"</c> and the lowercase hex SHA-256
/// of the UTF-8 bytes of the canonical JSON of the value.
/// <para>
/// Canonical JSON is RFC 8785 restricted to integers, written by hand (System.Text.Json would escape non-ASCII, <c>&lt;</c>,
/// <c>&gt;</c>, <c>&amp;</c> and <c>+</c>): object members sorted by key in UTF-16 code-unit order (ordinal), no whitespace,
/// strings escaped only for <c>"</c>, <c>\</c> and control characters below U+0020 (<c>\b \t \n \f \r</c> short forms, other
/// controls as lowercase <c>\u00xx</c>; everything else raw), <c>true</c> / <c>false</c> / <c>null</c>, and integers whose
/// magnitude is at most 2^53 - 1 as plain decimal. Numbers are decided by value, not by type: <c>1.0</c> is <c>1</c>,
/// <c>1e3</c> is <c>1000</c>, <c>-0.0</c> is <c>0</c>; a fractional part is refused, nothing is rounded. Anything else fails with <see cref="LunixiConfigurationException"/> that names
/// no value.
/// </para>
/// </summary>
internal static class IdentityAgentArgumentsDigest
{
    private const string Unsupported =
        "argumentsDigest accepts objects with string keys, lists, strings, booleans, null and integers from -9007199254740991 to " +
        "9007199254740991; pass amounts and decimals as strings.";

    private static readonly BigInteger MaxSafe = new(9_007_199_254_740_991L);
    private const string Hex = "0123456789abcdef";

    internal static string Digest(object? value)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(Canonical(value)));
        return "sha256:" + Convert.ToHexString(hash).ToLowerInvariant();
    }

    /// <summary>The canonical JSON text of the value.</summary>
    internal static string Canonical(object? value)
    {
        var builder = new StringBuilder();
        Write(value, builder, new HashSet<object>(ReferenceEqualityComparer.Instance));
        return builder.ToString();
    }

    private static LunixiConfigurationException Fail() => new(Unsupported);

    private static void Write(object? value, StringBuilder output, HashSet<object> open)
    {
        switch (value)
        {
            case null:
                output.Append("null");
                return;
            case bool flag:
                output.Append(flag ? "true" : "false");
                return;
            case string text:
                WriteString(text, output);
                return;
            case JsonElement element:
                WriteElement(element, output);
                return;
            case JsonValue node:
                WriteValueNode(node, output, open);
                return;
            case JsonObject node:
                Enter(node, open);
                WriteObject(node.Select(member => (member.Key, (object?)member.Value)), output, open);
                open.Remove(node);
                return;
            case JsonArray node:
                Enter(node, open);
                WriteArray(node.Select(item => (object?)item), output, open);
                open.Remove(node);
                return;
            case sbyte or byte or short or ushort or int or uint or long or ulong or BigInteger or decimal or double or float:
                output.Append(Integer(value));
                return;
            case IDictionary dictionary:
                Enter(dictionary, open);
                var members = new List<(string, object?)>();
                foreach (DictionaryEntry entry in dictionary)
                {
                    if (entry.Key is not string key) throw Fail();
                    members.Add((key, entry.Value));
                }
                WriteObject(members, output, open);
                open.Remove(dictionary);
                return;
            case IEnumerable<KeyValuePair<string, object?>> pairs:
                Enter(pairs, open);
                WriteObject(pairs.Select(pair => (pair.Key, pair.Value)), output, open);
                open.Remove(pairs);
                return;
            case IEnumerable list:
                Enter(list, open);
                WriteArray(list.Cast<object?>(), output, open);
                open.Remove(list);
                return;
            default:
                throw Fail();
        }
    }

    /// <summary>A value that contains itself has no JSON form.</summary>
    private static void Enter(object value, HashSet<object> open)
    {
        if (!open.Add(value)) throw Fail();
    }

    private static void WriteValueNode(JsonValue node, StringBuilder output, HashSet<object> open)
    {
        if (node.TryGetValue<JsonElement>(out var element))
        {
            WriteElement(element, output);
            return;
        }
        Write(node.GetValue<object>(), output, open);
    }

    private static void WriteObject(IEnumerable<(string Key, object? Value)> members, StringBuilder output, HashSet<object> open)
    {
        var sorted = members.ToList();
        // Ordinal comparison is UTF-16 code-unit order, the order RFC 8785 asks for (culture comparison is not).
        sorted.Sort((left, right) => string.CompareOrdinal(left.Key, right.Key));
        output.Append('{');
        for (var index = 0; index < sorted.Count; index++)
        {
            if (index > 0)
            {
                if (string.Equals(sorted[index - 1].Key, sorted[index].Key, StringComparison.Ordinal)) throw Fail();
                output.Append(',');
            }
            WriteString(sorted[index].Key, output);
            output.Append(':');
            Write(sorted[index].Value, output, open);
        }
        output.Append('}');
    }

    private static void WriteArray(IEnumerable<object?> items, StringBuilder output, HashSet<object> open)
    {
        output.Append('[');
        var first = true;
        foreach (var item in items)
        {
            if (!first) output.Append(',');
            first = false;
            Write(item, output, open);
        }
        output.Append(']');
    }

    private static void WriteElement(JsonElement element, StringBuilder output)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Null:
                output.Append("null");
                return;
            case JsonValueKind.True:
                output.Append("true");
                return;
            case JsonValueKind.False:
                output.Append("false");
                return;
            case JsonValueKind.String:
                WriteString(element.GetString()!, output);
                return;
            case JsonValueKind.Number:
                output.Append(IntegerText(element.GetRawText()));
                return;
            case JsonValueKind.Object:
                var members = new List<(string, object?)>();
                foreach (var property in element.EnumerateObject()) members.Add((property.Name, property.Value));
                WriteObject(members, output, new HashSet<object>(ReferenceEqualityComparer.Instance));
                return;
            case JsonValueKind.Array:
                WriteArray(element.EnumerateArray().Select(item => (object?)item), output,
                    new HashSet<object>(ReferenceEqualityComparer.Instance));
                return;
            default:
                throw Fail();
        }
    }

    /// <summary>A JSON number literal that is an integer within the safe range (<c>12.0</c> is 12; <c>12.5</c> and <c>1e-7</c> fail).</summary>
    private static string IntegerText(string raw)
    {
        BigInteger exact;
        if (raw.IndexOfAny(['.', 'e', 'E']) < 0)
        {
            exact = BigInteger.Parse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
        }
        else
        {
            if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)) throw Fail();
            exact = Integral(number);
        }
        return Checked(exact);
    }

    private static string Integer(object value)
    {
        var exact = value switch
        {
            sbyte number => new BigInteger(number),
            byte number => new BigInteger(number),
            short number => new BigInteger(number),
            ushort number => new BigInteger(number),
            int number => new BigInteger(number),
            uint number => new BigInteger(number),
            long number => new BigInteger(number),
            ulong number => new BigInteger(number),
            BigInteger number => number,
            decimal number => Integral(number),
            double number => Integral(number),
            float number => Integral(number),
            _ => throw Fail(),
        };
        return Checked(exact);
    }

    private static BigInteger Integral(decimal number)
    {
        if (decimal.Truncate(number) != number) throw Fail();
        return new BigInteger(number);
    }

    private static BigInteger Integral(double number)
    {
        if (double.IsNaN(number) || double.IsInfinity(number) || Math.Truncate(number) != number) throw Fail();
        return new BigInteger(number);
    }

    private static string Checked(BigInteger exact)
    {
        if (BigInteger.Abs(exact) > MaxSafe) throw Fail();
        return exact.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>RFC 8785 string: only <c>"</c>, <c>\</c> and controls below U+0020 are escaped; the rest is raw (UTF-8 on the wire).</summary>
    private static void WriteString(string text, StringBuilder output)
    {
        output.Append('"');
        for (var index = 0; index < text.Length; index++)
        {
            var c = text[index];
            if (char.IsHighSurrogate(c))
            {
                if (index + 1 >= text.Length || !char.IsLowSurrogate(text[index + 1])) throw Fail();
                output.Append(c).Append(text[++index]);
                continue;
            }
            if (char.IsLowSurrogate(c)) throw Fail();
            switch (c)
            {
                case '"': output.Append("\\\""); break;
                case '\\': output.Append("\\\\"); break;
                case '\b': output.Append("\\b"); break;
                case '\t': output.Append("\\t"); break;
                case '\n': output.Append("\\n"); break;
                case '\f': output.Append("\\f"); break;
                case '\r': output.Append("\\r"); break;
                default:
                    if (c < 0x20) output.Append("\\u00").Append(Hex[c >> 4]).Append(Hex[c & 0x0f]);
                    else output.Append(c);
                    break;
            }
        }
        output.Append('"');
    }
}
