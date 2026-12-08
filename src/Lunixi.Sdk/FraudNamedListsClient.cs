using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// Named lists, referenced in rule values as <c>@list:&lt;slug&gt;</c>. Needs the <c>fraud:manage_lists</c> permission. Writes
/// need an <c>actorId</c> (sent as <c>X-Actor-Id</c>, written to the audit log). Changes reach decisions within seconds; flows do
/// not need to be republished. Ready-made lists (<c>scope: "platform"</c>, <c>readOnly: true</c>) can be read but not changed.
/// </summary>
public sealed class FraudNamedListsClient
{
    private const string Path = "/api/v1/fraud/named-lists";
    private const string Actor = "the person in your organization making the change";
    private static readonly Regex Slug = new(FraudNamedListValues.SlugPattern.Replace("$", "\\z"), RegexOptions.CultureInvariant);
    private static readonly Regex Uuid = new("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\\z",
        RegexOptions.CultureInvariant);
    private readonly LunixiClient client;
    internal FraudNamedListsClient(LunixiClient client) => this.client = client;

    /// <summary>Your lists and the platform's ready-made lists; <c>Data</c> is <c>{ "lists": [...] }</c>.</summary>
    public Task<LunixiResponse> ListAsync(bool includeArchived = false, CancellationToken cancellationToken = default)
        => Send(HttpMethod.Get, includeArchived ? Path + "?includeArchived=true" : Path, null, null, cancellationToken);

    /// <summary>Creates a list (<c>slug</c>, <c>label</c>, <c>valueKind</c>, optional <c>description</c>). The slug and value kind
    /// cannot be changed later.</summary>
    public Task<LunixiResponse> CreateAsync(object list, string actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(list);
        var actor = Validation.ActorId(actorId, Actor);
        var body = CanonicalJson.Element(list);
        if (body.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException("Named list must be an object.");
        RejectUnknown(body, FraudNamedListValues.CreateFields, "named list");
        if (!(body.TryGetProperty("slug", out var slug) && slug.ValueKind == JsonValueKind.String && Slug.IsMatch(slug.GetString()!)))
            throw new LunixiConfigurationException("slug must start with a lowercase letter and hold 2-64 lowercase letters, digits or underscores.");
        if (!(body.TryGetProperty("label", out var label) && label.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(label.GetString())))
            throw new LunixiConfigurationException("label is required.");
        Text(body, "label", FraudNamedListValues.MaxLabelLength, "label");
        if (!(body.TryGetProperty("valueKind", out var kind) && kind.ValueKind == JsonValueKind.String &&
              FraudNamedListValues.ValueKinds.Contains(kind.GetString()!)))
            throw new LunixiConfigurationException($"valueKind must be one of: {string.Join(", ", FraudNamedListValues.ValueKinds)}.");
        Text(body, "description", FraudNamedListValues.MaxDescriptionLength, "description");
        return Send(HttpMethod.Post, Path, body, actor, cancellationToken);
    }

    /// <summary>Changes the <c>label</c> and/or <c>description</c> of a list.</summary>
    public Task<LunixiResponse> UpdateAsync(string listId, object changes, string actorId, CancellationToken cancellationToken = default)
    {
        var path = ListPath(listId);
        ArgumentNullException.ThrowIfNull(changes);
        var actor = Validation.ActorId(actorId, Actor);
        var body = CanonicalJson.Element(changes);
        if (body.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException("Named list changes must be an object.");
        RejectUnknown(body, FraudNamedListValues.UpdateFields, "named list update");
        if (!body.EnumerateObject().Any()) throw new LunixiConfigurationException("Pass label and/or description to change.");
        Text(body, "label", FraudNamedListValues.MaxLabelLength, "label");
        Text(body, "description", FraudNamedListValues.MaxDescriptionLength, "description");
        return Send(new HttpMethod("PATCH"), path, body, actor, cancellationToken);
    }

    /// <summary>Archives a list. A list used by a flow or rule group that is not archived is refused with 409
    /// <c>fraud.named_list.in_use</c> (<c>details.usage</c>).</summary>
    public Task<LunixiResponse> ArchiveAsync(string listId, string actorId, CancellationToken cancellationToken = default)
    {
        var path = ListPath(listId);
        var actor = Validation.ActorId(actorId, Actor);
        return Send(HttpMethod.Delete, path, null, actor, cancellationToken);
    }

    /// <summary>One page of a list's values; <c>Data</c> is <c>{ list, items, total, limit, offset }</c>. Personal data kinds are
    /// returned masked; <paramref name="search"/> matches an exact value.</summary>
    public Task<LunixiResponse> ListItemsAsync(string listId, int? limit = null, int? offset = null, string? search = null,
        CancellationToken cancellationToken = default)
    {
        var path = ListPath(listId) + "/items";
        var query = new List<string>();
        if (limit is { } size)
        {
            if (size is < 1 or > FraudNamedListValues.MaxPageSize)
                throw new LunixiConfigurationException($"limit must be an integer from 1 to {FraudNamedListValues.MaxPageSize}.");
            query.Add("limit=" + size.ToString(CultureInfo.InvariantCulture));
        }
        if (offset is { } skip)
        {
            if (skip < 0) throw new LunixiConfigurationException("offset must be a non-negative integer.");
            query.Add("offset=" + skip.ToString(CultureInfo.InvariantCulture));
        }
        if (!string.IsNullOrEmpty(search))
        {
            if (search.Length > FraudNamedListValues.MaxValueLength)
                throw new LunixiConfigurationException($"search must be a string of at most {FraudNamedListValues.MaxValueLength} characters.");
            query.Add("search=" + Uri.EscapeDataString(search));
        }
        return Send(HttpMethod.Get, query.Count == 0 ? path : path + "?" + string.Join("&", query), null, null, cancellationToken);
    }

    /// <summary>
    /// Adds up to 5,000 values (<c>value</c>, optional <c>note</c> and <c>expiresAt</c>). Values already on the list are reported,
    /// not rewritten. Every row comes back with a <c>verdict</c> (<see cref="FraudNamedListValues.ItemVerdicts"/>) and, when
    /// invalid, a <c>reason</c> (<see cref="FraudNamedListValues.ItemReasons"/>). With <paramref name="dryRun"/> true nothing is
    /// written.
    /// </summary>
    public Task<LunixiResponse> AddItemsAsync(string listId, IReadOnlyList<object> items, string actorId, bool? dryRun = null,
        CancellationToken cancellationToken = default)
    {
        var path = ListPath(listId) + "/items";
        ArgumentNullException.ThrowIfNull(items);
        var actor = Validation.ActorId(actorId, Actor);
        CallSize(items.Count, "items");
        var rows = new List<JsonElement>(items.Count);
        for (var index = 0; index < items.Count; index++)
        {
            var where = $"items[{index}]";
            var item = items[index] is null ? default : CanonicalJson.Element(items[index]);
            if (item.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException($"{where} must be an object.");
            RejectUnknown(item, FraudNamedListValues.ItemFields, where);
            if (!(item.TryGetProperty("value", out var value) && value.ValueKind == JsonValueKind.String &&
                  value.GetString() is { Length: > 0 and <= FraudNamedListValues.MaxValueLength }))
                throw new LunixiConfigurationException(
                    $"{where}.value must be a non-empty string of at most {FraudNamedListValues.MaxValueLength} characters.");
            Text(item, "note", FraudNamedListValues.MaxNoteLength, where + ".note");
            if (item.TryGetProperty("expiresAt", out var expiresAt) && !(expiresAt.ValueKind == JsonValueKind.String &&
                DateTimeOffset.TryParse(expiresAt.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _)))
                throw new LunixiConfigurationException($"{where}.expiresAt must be an ISO 8601 date-time string.");
            rows.Add(item);
        }
        var body = new Dictionary<string, object> { ["items"] = rows };
        if (dryRun is { } preview) body["dryRun"] = preview;
        return Send(HttpMethod.Post, path, body, actor, cancellationToken);
    }

    /// <summary>Removes values by value and/or by item id (up to 5,000 together). <c>Data</c> carries <c>removed</c>,
    /// <c>notFound</c>, <c>invalid</c>, <c>listVersion</c>, <c>itemCount</c>.</summary>
    public Task<LunixiResponse> RemoveItemsAsync(string listId, IReadOnlyList<string>? values, IReadOnlyList<string>? itemIds,
        string actorId, CancellationToken cancellationToken = default)
    {
        var path = ListPath(listId) + "/items/remove";
        var actor = Validation.ActorId(actorId, Actor);
        CallSize((values?.Count ?? 0) + (itemIds?.Count ?? 0), "values and itemIds together");
        if ((values ?? []).Concat(itemIds ?? []).Any(string.IsNullOrEmpty))
            throw new LunixiConfigurationException("values and itemIds must be non-empty strings.");
        if (itemIds is not null && itemIds.Any(id => !Uuid.IsMatch(id)))
            throw new LunixiConfigurationException("itemIds must hold item UUIDs.");
        var body = new Dictionary<string, object>();
        if (values is { Count: > 0 }) body["values"] = values;
        if (itemIds is { Count: > 0 }) body["itemIds"] = itemIds;
        return Send(HttpMethod.Post, path, body, actor, cancellationToken);
    }

    private Task<LunixiResponse> Send(HttpMethod method, string path, object? body, string? actor, CancellationToken cancellationToken)
        => client.SendCoreAsync(method, path, body, null, false, Validation.MaxIdempotencyKeyLength, cancellationToken, actorId: actor);

    private static string ListPath(string listId)
    {
        if (listId is null || !Uuid.IsMatch(listId)) throw new LunixiConfigurationException("listId must be the list's UUID.");
        return Path + "/" + Uri.EscapeDataString(listId);
    }

    private static void CallSize(int count, string what)
    {
        if (count is < 1 or > FraudNamedListValues.MaxItemsPerCall)
            throw new LunixiConfigurationException($"{what} must hold 1 to {FraudNamedListValues.MaxItemsPerCall} entries per call.");
    }

    private static void RejectUnknown(JsonElement value, IReadOnlyList<string> allowed, string where)
    {
        foreach (var property in value.EnumerateObject())
            if (!allowed.Contains(property.Name))
                throw new LunixiConfigurationException($"Unknown {where} field \"{property.Name}\"; the gateway rejects it with 400.");
    }

    private static void Text(JsonElement value, string name, int max, string field)
    {
        if (value.TryGetProperty(name, out var item) && !(item.ValueKind == JsonValueKind.String && item.GetString()!.Length <= max))
            throw new LunixiConfigurationException($"{field} must be a string of at most {max} characters.");
    }
}
