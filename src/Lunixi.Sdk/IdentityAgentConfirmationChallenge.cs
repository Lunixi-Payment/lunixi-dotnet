using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// The derived challenge of a reservation confirmation, checked on your side (the Node SDK's <c>confirmation-challenge.js</c>):
/// <c>contextDigest</c> is the lowercase hex SHA-256 of the UTF-8 canonical JSON of <c>context</c> (the canonical JSON of
/// <see cref="IdentityAgentArgumentsDigest"/>; the context holds only strings, null and the integer <c>v</c>), and <c>challenge</c>
/// is <c>base64url(SHA-256(serverNonce bytes (32) ‖ contextDigest bytes (32)))</c> without padding.
/// </summary>
internal static class IdentityAgentConfirmationChallenge
{
    internal const string ContextType = "agent_confirmation_context";
    internal const int ContextVersion = 1;
    private const int NonceBytes = 32;
    private static readonly Regex ServerNonce = new(@"\A[A-Za-z0-9_-]{43}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Digest = new(@"\A[0-9a-f]{64}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Challenge = new(@"\A[A-Za-z0-9_-]{43}\z", RegexOptions.CultureInvariant);

    internal static string ContextDigest(JsonElement context)
    {
        if (context.ValueKind != JsonValueKind.Object)
            throw new LunixiConfigurationException("ConfirmationContextDigest takes the context object of the challenge answer.");
        return DigestOf(context);
    }

    internal static string Derive(string? serverNonce, string? contextDigest)
    {
        var nonce = Nonce(serverNonce) ?? throw new LunixiConfigurationException("serverNonce must be the base64url of 32 bytes.");
        if (contextDigest is null || !Digest.IsMatch(contextDigest))
            throw new LunixiConfigurationException("contextDigest must be 64 lowercase hex characters.");
        return ChallengeOf(nonce, contextDigest);
    }

    internal static bool Verify(JsonElement answer)
    {
        if (answer.ValueKind != JsonValueKind.Object)
        {
            throw new LunixiConfigurationException(
                "VerifyConfirmationChallenge takes the challenge answer { serverNonce, context, challenge, contextDigest? }.");
        }
        var nonce = answer.TryGetProperty("serverNonce", out var serverNonce) && serverNonce.ValueKind == JsonValueKind.String
            ? Nonce(serverNonce.GetString())
            : null;
        if (nonce is null || !answer.TryGetProperty("context", out var context) || !Verifiable(context)) return false;
        if (!answer.TryGetProperty("challenge", out var challengeElement) || challengeElement.ValueKind != JsonValueKind.String) return false;
        var challenge = challengeElement.GetString()!;
        if (!Challenge.IsMatch(challenge)) return false;
        var hasDigest = answer.TryGetProperty("contextDigest", out var digestElement);
        string? given = null;
        if (hasDigest)
        {
            if (digestElement.ValueKind != JsonValueKind.String) return false;
            given = digestElement.GetString()!;
            if (!Digest.IsMatch(given)) return false;
        }
        string digest;
        try
        {
            digest = DigestOf(context);
        }
        catch (LunixiConfigurationException)
        {
            return false;
        }
        var digestMatches = !hasDigest || Same(digest, given!);
        var challengeMatches = Same(ChallengeOf(nonce, digest), challenge);
        return digestMatches & challengeMatches;
    }

    /// <summary><c>typ</c> and <c>v</c> known, every other member a string or null.</summary>
    private static bool Verifiable(JsonElement context)
    {
        if (context.ValueKind != JsonValueKind.Object) return false;
        if (!context.TryGetProperty("typ", out var typ) || typ.ValueKind != JsonValueKind.String || typ.GetString() != ContextType) return false;
        if (!context.TryGetProperty("v", out var version) || version.ValueKind != JsonValueKind.Number ||
            !version.TryGetDecimal(out var number) || number != ContextVersion)
        {
            return false;
        }
        foreach (var member in context.EnumerateObject())
        {
            if (member.Name != "v" && member.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null)) return false;
        }
        return true;
    }

    private static string DigestOf(JsonElement context) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(IdentityAgentArgumentsDigest.Canonical(context)))).ToLowerInvariant();

    /// <summary>Strict unpadded base64url of exactly 32 bytes, or null.</summary>
    private static byte[]? Nonce(string? value)
    {
        if (value is null || !ServerNonce.IsMatch(value)) return null;
        var standard = value.Replace('-', '+').Replace('_', '/');
        standard = standard.PadRight(standard.Length + (4 - standard.Length % 4) % 4, '=');
        byte[] decoded;
        try
        {
            decoded = Convert.FromBase64String(standard);
        }
        catch (FormatException)
        {
            return null;
        }
        return decoded.Length == NonceBytes && Base64Url(decoded) == value ? decoded : null;
    }

    private static string ChallengeOf(byte[] nonce, string contextDigest) =>
        Base64Url(SHA256.HashData([.. nonce, .. Convert.FromHexString(contextDigest)]));

    /// <summary>Constant-time equality (hashed to the same length first; the lengths are compared too).</summary>
    private static bool Same(string left, string right) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(left)), SHA256.HashData(Encoding.UTF8.GetBytes(right)))
        & left.Length == right.Length;

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
