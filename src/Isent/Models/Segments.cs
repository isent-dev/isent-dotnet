using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A segment of contacts.</summary>
public sealed record Segment : IsentModel
{
    /// <summary>Always <c>segment</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "segment";

    /// <summary>Unique id, starts with <c>seg_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The segment's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The filter that picks its contacts, keys as you set them; null for a manual segment.</summary>
    [JsonPropertyName("filter")]
    public IReadOnlyDictionary<string, JsonElement>? Filter { get; init; }

    /// <summary>How many contacts it has.</summary>
    [JsonPropertyName("contacts_count")]
    public int ContactsCount { get; init; }

    /// <summary>When the segment was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The answer to <c>segments.contacts.add</c>.</summary>
public sealed record SegmentContactsAdded : IsentModel
{
    /// <summary>Always <c>segment</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "segment";

    /// <summary>The segment's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>Contacts found and added (unknown ones are skipped).</summary>
    [JsonPropertyName("added")]
    public int Added { get; init; }

    /// <summary>How many contacts the segment has now.</summary>
    [JsonPropertyName("contacts_count")]
    public int ContactsCount { get; init; }
}

/// <summary>The answer to <c>segments.contacts.remove</c>.</summary>
public sealed record SegmentContactRemoved : IsentModel
{
    /// <summary>Always <c>segment</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "segment";

    /// <summary>The segment's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>How many contacts the segment has now.</summary>
    [JsonPropertyName("contacts_count")]
    public int ContactsCount { get; init; }
}

/// <summary>The parameters of <c>segments.create</c>.</summary>
public sealed record CreateSegmentRequest
{
    /// <summary>The name, 1 to 100 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>A filter that picks the contacts; keys are sent as written.</summary>
    [JsonPropertyName("filter")]
    public IReadOnlyDictionary<string, object?>? Filter { get; init; }
}

/// <summary>The parameters of <c>segments.update</c>. Properties left unset are not changed.</summary>
public sealed record UpdateSegmentRequest
{
    /// <summary>The name, 1 to 100 characters.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The filter; set to null to remove it. Keys are sent as written.</summary>
    [JsonPropertyName("filter")]
    public Optional<IReadOnlyDictionary<string, object?>?> Filter { get; init; }
}

/// <summary>The parameters of <c>segments.contacts.add</c>: contacts by id, by email, or both.</summary>
public sealed record AddSegmentContactsRequest
{
    /// <summary>Contact ids, up to 1000.</summary>
    [JsonPropertyName("contact_ids")]
    public IReadOnlyList<string>? ContactIds { get; init; }

    /// <summary>Contact email addresses, up to 1000.</summary>
    [JsonPropertyName("emails")]
    public IReadOnlyList<string>? Emails { get; init; }
}
