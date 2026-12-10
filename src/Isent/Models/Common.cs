using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>
/// A list as the API returns it. For paginated operations it is one page (newest first) and <see cref="HasMore"/>
/// says whether more follow; the other lists are complete and answer false.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
public sealed record IsentList<T> : IsentModel
{
    /// <summary>Always <c>list</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "list";

    /// <summary>More items follow: pass the last item's id as <c>After</c>, or use <c>ListAllAsync</c>.</summary>
    [JsonPropertyName("has_more")]
    public bool HasMore { get; init; }

    /// <summary>The items.</summary>
    [JsonPropertyName("data")]
    public IReadOnlyList<T> Data { get; init; } = Array.Empty<T>();
}

/// <summary>What a delete returns.</summary>
public sealed record DeletedObject : IsentModel
{
    /// <summary>The kind of object deleted: <c>domain</c>, <c>api_key</c>, <c>contact</c>, <c>segment</c>, <c>topic</c>, <c>broadcast</c>, <c>template</c> or <c>webhook</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "";

    /// <summary>The deleted object's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>Always true.</summary>
    [JsonPropertyName("deleted")]
    public bool Deleted { get; init; }
}

/// <summary>The query of a paginated list: page size and cursor.</summary>
public abstract record PageRequest
{
    /// <summary>Items per page, 1 to 100. The API's default is 20.</summary>
    [JsonPropertyName("limit")]
    public int? Limit { get; init; }

    /// <summary>Return items after this id: the last id of the previous page.</summary>
    [JsonPropertyName("after")]
    public string? After { get; init; }
}
