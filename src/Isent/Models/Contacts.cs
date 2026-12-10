using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A contact in your audience.</summary>
public sealed record Contact : IsentModel
{
    /// <summary>Always <c>contact</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "contact";

    /// <summary>Unique id, starts with <c>ct_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The email address.</summary>
    [JsonPropertyName("email")]
    public string Email { get; init; } = "";

    /// <summary>The first name.</summary>
    [JsonPropertyName("first_name")]
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    [JsonPropertyName("last_name")]
    public string? LastName { get; init; }

    /// <summary>Unsubscribed from every broadcast.</summary>
    [JsonPropertyName("unsubscribed")]
    public bool Unsubscribed { get; init; }

    /// <summary>Your own properties (strings, numbers, booleans or null), keys as you set them.</summary>
    [JsonPropertyName("properties")]
    public IReadOnlyDictionary<string, JsonElement> Properties { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>When the contact was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the contact last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>A contact's subscription to one topic.</summary>
public sealed record ContactTopic
{
    /// <summary>The topic's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The topic's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>Whether the contact receives broadcasts sent to this topic.</summary>
    [JsonPropertyName("subscribed")]
    public bool Subscribed { get; init; }
}

/// <summary>Subscribe a contact to a topic, or unsubscribe it.</summary>
/// <param name="Id">The topic's id.</param>
/// <param name="Subscribed">True to subscribe, false to unsubscribe.</param>
public sealed record TopicSubscription(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("subscribed")] bool Subscribed);

/// <summary>The parameters of <c>contacts.create</c>.</summary>
public sealed record CreateContactRequest
{
    /// <summary>The email address.</summary>
    [JsonPropertyName("email")]
    public required string Email { get; init; }

    /// <summary>The first name.</summary>
    [JsonPropertyName("first_name")]
    public string? FirstName { get; init; }

    /// <summary>The last name.</summary>
    [JsonPropertyName("last_name")]
    public string? LastName { get; init; }

    /// <summary>Unsubscribed from every broadcast.</summary>
    [JsonPropertyName("unsubscribed")]
    public bool? Unsubscribed { get; init; }

    /// <summary>Your own properties: strings, numbers, booleans or null. Keys are sent as written.</summary>
    [JsonPropertyName("properties")]
    public IReadOnlyDictionary<string, object?>? Properties { get; init; }

    /// <summary>Topic subscriptions to set.</summary>
    [JsonPropertyName("topics")]
    public IReadOnlyList<TopicSubscription>? Topics { get; init; }

    /// <summary>Segments to add the contact to.</summary>
    [JsonPropertyName("segment_ids")]
    public IReadOnlyList<string>? SegmentIds { get; init; }
}

/// <summary>
/// The parameters of <c>contacts.update</c>. Properties left unset (null) are not changed; an empty collection is sent
/// as one.
/// </summary>
public sealed record UpdateContactRequest
{
    /// <summary>The first name; set to null to clear it.</summary>
    [JsonPropertyName("first_name")]
    public Optional<string?> FirstName { get; init; }

    /// <summary>The last name; set to null to clear it.</summary>
    [JsonPropertyName("last_name")]
    public Optional<string?> LastName { get; init; }

    /// <summary>True unsubscribes from every broadcast.</summary>
    [JsonPropertyName("unsubscribed")]
    public bool? Unsubscribed { get; init; }

    /// <summary>Properties to merge into the contact's; keys are sent as written.</summary>
    [JsonPropertyName("properties")]
    public IReadOnlyDictionary<string, object?>? Properties { get; init; }

    /// <summary>Topic subscriptions to set.</summary>
    [JsonPropertyName("topics")]
    public IReadOnlyList<TopicSubscription>? Topics { get; init; }
}

/// <summary>The query of <c>contacts.list</c>.</summary>
public sealed record ListContactsRequest : PageRequest
{
    /// <summary>Only contacts whose email or name contains this text.</summary>
    [JsonPropertyName("search")]
    public string? Search { get; init; }

    /// <summary>Only contacts in this segment.</summary>
    [JsonPropertyName("segment_id")]
    public string? SegmentId { get; init; }
}
