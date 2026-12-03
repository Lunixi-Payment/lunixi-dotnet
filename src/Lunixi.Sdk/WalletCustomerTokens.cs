using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Lunixi;

/// <summary>
/// The stored session of one customer: the tokens of a <see cref="WalletCustomerSessionsClient.CompleteAsync"/> (or refresh)
/// answer. <see cref="ExpiresAt"/> and <see cref="RefreshExpiresAt"/> are epoch seconds (<c>ExpiresAt</c> = the time of
/// saving + <c>expiresIn</c>). The tokens are secrets: encrypt the record at rest. Each portal call and each refresh also
/// carries the signature of the key that opened the session, so a leaked token alone does not open the wallet; keep them
/// encrypted all the same. <see cref="ToString"/> prints no token.
/// </summary>
public sealed class WalletCustomerTokenRecord
{
    /// <summary>The access token (<c>at_cust_…</c>).</summary>
    public string AccessToken { get; }
    /// <summary>The refresh token (<c>at_custr_…</c>).</summary>
    public string RefreshToken { get; }
    /// <summary>The session id, if the gateway sent one.</summary>
    public string? SessionId { get; }
    /// <summary>When the access token expires (epoch seconds).</summary>
    public long ExpiresAt { get; }
    /// <summary>When the refresh token expires (epoch seconds).</summary>
    public long RefreshExpiresAt { get; }

    /// <summary>Creates a record, for example when reading one back from your store.</summary>
    [JsonConstructor]
    public WalletCustomerTokenRecord(string accessToken, string refreshToken, string? sessionId, long expiresAt, long refreshExpiresAt)
    {
        AccessToken = accessToken; RefreshToken = refreshToken; SessionId = sessionId;
        ExpiresAt = expiresAt; RefreshExpiresAt = refreshExpiresAt;
    }

    /// <summary>Returns no token.</summary>
    public override string ToString() => $"WalletCustomerTokenRecord {{ SessionId = {SessionId}, ExpiresAt = {ExpiresAt}, Tokens = [REDACTED] }}";
}

/// <summary>
/// Keeps one <see cref="WalletCustomerTokenRecord"/> per customer key (for example <c>programId + ":" + externalCustomerId</c>).
/// <see cref="GetAsync"/> returns null when nothing is stored. Encrypting the records is your job.
/// <para>
/// Refresh is single-flight per customer key inside the process (every <see cref="WalletPortalClient"/> of one
/// <see cref="LunixiClient"/> shares it). When several processes or servers share the store, implement
/// <see cref="IWalletCustomerTokenLock"/> as well: a refresh token sent twice revokes the whole session (401
/// <c>AUTH_REFRESH_REUSED</c>).
/// </para>
/// </summary>
public interface IWalletCustomerTokenStore
{
    /// <summary>The stored record, or null.</summary>
    ValueTask<WalletCustomerTokenRecord?> GetAsync(string customerKey, CancellationToken cancellationToken);
    /// <summary>Stores (replaces) the record.</summary>
    ValueTask SetAsync(string customerKey, WalletCustomerTokenRecord record, CancellationToken cancellationToken);
    /// <summary>Removes the record.</summary>
    ValueTask DeleteAsync(string customerKey, CancellationToken cancellationToken);
}

/// <summary>
/// The optional lock of a shared <see cref="IWalletCustomerTokenStore"/>: runs <c>work</c> while holding a lock on the
/// customer key that every process sharing the store respects (a database row lock, a distributed lock).
/// </summary>
public interface IWalletCustomerTokenLock
{
    /// <summary>Runs <paramref name="work"/> inside the lock and returns its result.</summary>
    Task<T> WithLockAsync<T>(string customerKey, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken);
}

/// <summary>Keeps the records in this process: for tests and single-process servers only. Thread-safe.</summary>
public sealed class InMemoryWalletCustomerTokenStore : IWalletCustomerTokenStore
{
    private readonly ConcurrentDictionary<string, WalletCustomerTokenRecord> records = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public ValueTask<WalletCustomerTokenRecord?> GetAsync(string customerKey, CancellationToken cancellationToken)
        => ValueTask.FromResult<WalletCustomerTokenRecord?>(records.TryGetValue(customerKey, out var record) ? record : null);

    /// <inheritdoc />
    public ValueTask SetAsync(string customerKey, WalletCustomerTokenRecord record, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(record);
        records[customerKey] = record;
        return ValueTask.CompletedTask;
    }

    /// <inheritdoc />
    public ValueTask DeleteAsync(string customerKey, CancellationToken cancellationToken)
    {
        records.TryRemove(customerKey, out _);
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Hands out a usable access token per customer and refreshes it, one refresh at a time per customer key (every portal
/// client of one <see cref="LunixiClient"/> shares this).
/// </summary>
internal sealed class WalletCustomerTokens
{
    /// <summary>How long to wait for another process's refresh (the gateway's refresh lock lasts 5 s).</summary>
    internal static readonly TimeSpan[] RefreshInProgressWaits =
        [TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(500), TimeSpan.FromMilliseconds(1000), TimeSpan.FromMilliseconds(1500)];

    private readonly WalletCustomerSessionsClient sessions;
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private readonly Dictionary<string, Task<WalletCustomerTokenRecord>> inflight = new(StringComparer.Ordinal);

    internal WalletCustomerTokens(WalletCustomerSessionsClient sessions, TimeProvider clock)
    {
        this.sessions = sessions;
        this.clock = clock;
    }

    internal long Now => clock.GetUtcNow().ToUnixTimeSeconds();

    /// <summary>The stored record; a missing session is <see cref="WalletCustomerSessionExpiredException"/> (status 0).</summary>
    internal async Task<WalletCustomerTokenRecord> ReadAsync(string customerKey, IWalletCustomerTokenStore store, CancellationToken cancellationToken)
    {
        var record = await store.GetAsync(customerKey, cancellationToken).ConfigureAwait(false)
            ?? throw new WalletCustomerSessionExpiredException(null, customerKey, "No customer session is stored for this customer; start a new session.");
        if (string.IsNullOrEmpty(record.AccessToken) || string.IsNullOrEmpty(record.RefreshToken) || record.ExpiresAt <= 0 || record.RefreshExpiresAt <= 0)
            throw new LunixiConfigurationException("The token store returned a record without accessToken, refreshToken, expiresAt and refreshExpiresAt.");
        return record;
    }

    internal async Task<WalletCustomerTokenRecord> SaveAsync(string customerKey, IWalletCustomerTokenStore store, JsonElement issued, CancellationToken cancellationToken)
    {
        var record = Record(issued, null, Now);
        await store.SetAsync(customerKey, record, cancellationToken).ConfigureAwait(false);
        return record;
    }

    /// <summary>An access token valid for at least <paramref name="skewSeconds"/> more; refreshed first otherwise.</summary>
    internal async Task<string> AccessTokenAsync(string customerKey, IWalletCustomerTokenStore store, int skewSeconds, CancellationToken cancellationToken)
    {
        var record = await ReadAsync(customerKey, store, cancellationToken).ConfigureAwait(false);
        if (record.ExpiresAt - skewSeconds > Now) return record.AccessToken;
        return (await RefreshAsync(customerKey, store, record.AccessToken, cancellationToken).ConfigureAwait(false)).AccessToken;
    }

    /// <summary>
    /// Refreshes the customer's session once, however many calls ask at the same time. <paramref name="staleAccessToken"/> is
    /// the token the caller found unusable: when the store already holds another, unexpired one (refreshed meanwhile, here or
    /// by another process), that one is used and no refresh is sent.
    /// </summary>
    internal Task<WalletCustomerTokenRecord> RefreshAsync(string customerKey, IWalletCustomerTokenStore store, string staleAccessToken, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (inflight.TryGetValue(customerKey, out var running)) return running;
            var task = RunAsync(customerKey, store, staleAccessToken, cancellationToken);
            inflight[customerKey] = task;
            return task;
        }
    }

    private async Task<WalletCustomerTokenRecord> RunAsync(string customerKey, IWalletCustomerTokenStore store, string staleAccessToken, CancellationToken cancellationToken)
    {
        // Leave the caller's lock before any work, so the flight is registered before it can finish.
        await Task.Yield();
        try
        {
            if (store is IWalletCustomerTokenLock locking)
                return await locking.WithLockAsync(customerKey, token => RotateAsync(customerKey, store, staleAccessToken, token), cancellationToken).ConfigureAwait(false);
            return await RotateAsync(customerKey, store, staleAccessToken, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            lock (gate) inflight.Remove(customerKey);
        }
    }

    private async Task<WalletCustomerTokenRecord> RotateAsync(string customerKey, IWalletCustomerTokenStore store, string staleAccessToken, CancellationToken cancellationToken)
    {
        var current = await ReadAsync(customerKey, store, cancellationToken).ConfigureAwait(false);
        var now = Now;
        if (current.AccessToken != staleAccessToken && current.ExpiresAt > now) return current;
        if (current.RefreshExpiresAt <= now)
        {
            await store.DeleteAsync(customerKey, cancellationToken).ConfigureAwait(false);
            throw new WalletCustomerSessionExpiredException(null, customerKey, "The customer session has expired; start a new session.");
        }
        JsonElement issued;
        try
        {
            issued = await sessions.RefreshAsync(current.RefreshToken, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        catch (LunixiApiException error) when (error.Code == WalletCustomerSessionErrorCodes.RefreshInProgress)
        {
            return await AwaitOtherRefreshAsync(customerKey, store, current.RefreshToken, error, cancellationToken).ConfigureAwait(false);
        }
        catch (WalletCustomerSessionException error)
        {
            error.CustomerKey ??= customerKey;
            if (error.SessionEnded) await store.DeleteAsync(customerKey, cancellationToken).ConfigureAwait(false);
            throw;
        }
        var record = Record(issued, current, Now);
        await store.SetAsync(customerKey, record, cancellationToken).ConfigureAwait(false);
        return record;
    }

    /// <summary>
    /// Another process holds the gateway's refresh lock for this session. The same refresh token is never sent again (it may
    /// already be rotated, which would revoke the session): the store is read again until the other process has stored the
    /// new tokens.
    /// </summary>
    private async Task<WalletCustomerTokenRecord> AwaitOtherRefreshAsync(string customerKey, IWalletCustomerTokenStore store, string oldRefreshToken,
        LunixiApiException error, CancellationToken cancellationToken)
    {
        foreach (var wait in RefreshInProgressWaits)
        {
            await Task.Delay(wait, clock, cancellationToken).ConfigureAwait(false);
            var record = await store.GetAsync(customerKey, cancellationToken).ConfigureAwait(false);
            if (record is not null && record.RefreshToken != oldRefreshToken && record.ExpiresAt > Now) return record;
        }
        throw new WalletCustomerSessionException("Another refresh of this customer session is in progress; retry shortly.", error, false, customerKey);
    }

    /// <summary>
    /// The stored record of a complete or refresh answer (<c>{ accessToken "at_cust_…", refreshToken "at_custr_…", sessionId,
    /// expiresIn, refreshExpiresAt }</c>).
    /// </summary>
    internal static WalletCustomerTokenRecord Record(JsonElement issued, WalletCustomerTokenRecord? previous, long now)
    {
        var access = LunixiClient.Property(issued, "accessToken");
        var refresh = LunixiClient.Property(issued, "refreshToken");
        var expiresIn = Seconds(issued, "expiresIn");
        var refreshExpiresAt = Seconds(issued, "refreshExpiresAt");
        if (access is null || !access.StartsWith("at_cust_", StringComparison.Ordinal) || refresh is null ||
            !refresh.StartsWith("at_custr_", StringComparison.Ordinal) || expiresIn is not > 0 || refreshExpiresAt is null)
            throw new LunixiTransportException("The customer session answer did not carry customer tokens.");
        return new WalletCustomerTokenRecord(access, refresh, LunixiClient.Property(issued, "sessionId") ?? previous?.SessionId,
            now + (long)Math.Floor(expiresIn.Value), (long)Math.Floor(refreshExpiresAt.Value));
    }

    private static double? Seconds(JsonElement owner, string name)
    {
        if (owner.ValueKind != JsonValueKind.Object || !owner.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number) && double.IsFinite(number)) return number;
        if (value.ValueKind == JsonValueKind.String && double.TryParse(value.GetString(), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var parsed) && double.IsFinite(parsed)) return parsed;
        return null;
    }
}
