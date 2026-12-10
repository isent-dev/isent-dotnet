using System;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A subscription topic.</summary>
public sealed record Topic : IsentModel
{
    /// <summary>Always <c>topic</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "topic";

    /// <summary>Unique id, starts with <c>top_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The topic's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The description.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary><c>opt_in</c> or <c>opt_out</c>.</summary>
    [JsonPropertyName("default_subscription")]
    public string DefaultSubscription { get; init; } = "";

    /// <summary><c>public</c> or <c>private</c>.</summary>
    [JsonPropertyName("visibility")]
    public string Visibility { get; init; } = "";

    /// <summary>When the topic was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The parameters of <c>topics.create</c>.</summary>
public sealed record CreateTopicRequest
{
    /// <summary>The name, 1 to 100 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>The description, up to 300 characters.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary><c>opt_in</c> or <c>opt_out</c>.</summary>
    [JsonPropertyName("default_subscription")]
    public string? DefaultSubscription { get; init; }

    /// <summary><c>public</c> or <c>private</c>.</summary>
    [JsonPropertyName("visibility")]
    public string? Visibility { get; init; }
}

/// <summary>The parameters of <c>topics.update</c>. Properties left unset are not changed.</summary>
public sealed record UpdateTopicRequest
{
    /// <summary>The name, 1 to 100 characters.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The description; set to null to clear it.</summary>
    [JsonPropertyName("description")]
    public Optional<string?> Description { get; init; }

    /// <summary><c>opt_in</c> or <c>opt_out</c>.</summary>
    [JsonPropertyName("default_subscription")]
    public string? DefaultSubscription { get; init; }

    /// <summary><c>public</c> or <c>private</c>.</summary>
    [JsonPropertyName("visibility")]
    public string? Visibility { get; init; }
}
