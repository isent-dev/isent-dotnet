using System;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>An address isent does not send to.</summary>
public sealed record Suppression : IsentModel
{
    /// <summary>Always <c>suppression</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "suppression";

    /// <summary>Unique id, starts with <c>sup_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The suppressed address.</summary>
    [JsonPropertyName("email")]
    public string Email { get; init; } = "";

    /// <summary><c>bounce</c>, <c>complaint</c>, <c>unsubscribe</c> or <c>manual</c>.</summary>
    [JsonPropertyName("reason")]
    public string Reason { get; init; } = "";

    /// <summary>The email that bounced or was marked as spam.</summary>
    [JsonPropertyName("source_email_id")]
    public string? SourceEmailId { get; init; }

    /// <summary>A note on why.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; init; }

    /// <summary>When it was suppressed.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>What <c>suppressions.delete</c> returns.</summary>
public sealed record DeletedSuppression : IsentModel
{
    /// <summary>Always <c>suppression</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "suppression";

    /// <summary>The suppression's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The address, which isent can send to again.</summary>
    [JsonPropertyName("email")]
    public string Email { get; init; } = "";

    /// <summary>Always true.</summary>
    [JsonPropertyName("deleted")]
    public bool Deleted { get; init; }
}

/// <summary>The parameters of <c>suppressions.create</c>.</summary>
public sealed record CreateSuppressionRequest
{
    /// <summary>The address to suppress.</summary>
    [JsonPropertyName("email")]
    public required string Email { get; init; }

    /// <summary>A note on why, up to 300 characters.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; init; }
}

/// <summary>The query of <c>suppressions.list</c>.</summary>
public sealed record ListSuppressionsRequest : PageRequest
{
    /// <summary>Only this reason: <c>bounce</c>, <c>complaint</c>, <c>unsubscribe</c> or <c>manual</c>.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    /// <summary>Only addresses containing this text.</summary>
    [JsonPropertyName("search")]
    public string? Search { get; init; }
}
