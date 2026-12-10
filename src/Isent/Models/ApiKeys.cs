using System;
using System.Text;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>An API key. Its token is returned only when it is created.</summary>
public record ApiKey : IsentModel
{
    /// <summary>Always <c>api_key</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "api_key";

    /// <summary>Unique id, starts with <c>key_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The key's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The start of the token, to recognise the key.</summary>
    [JsonPropertyName("token_prefix")]
    public string TokenPrefix { get; init; } = "";

    /// <summary><c>full_access</c> or <c>sending_access</c>.</summary>
    [JsonPropertyName("permission")]
    public string Permission { get; init; } = "";

    /// <summary>The one domain a <c>sending_access</c> key may send from; null for all.</summary>
    [JsonPropertyName("domain_id")]
    public string? DomainId { get; init; }

    /// <summary>When the key was last used; null if never.</summary>
    [JsonPropertyName("last_used_at")]
    public DateTimeOffset? LastUsedAt { get; init; }

    /// <summary>When the key was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>
    /// When the key stops working; null when it never does. Keys from <c>isent login --web</c> expire, and a key
    /// created with an expiring key expires with it.
    /// </summary>
    [JsonPropertyName("expires_at")]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>
    /// The API key this key was created with; null when a person created it (in the dashboard or with
    /// <c>isent login --web</c>). Revoking that key revokes this one too.
    /// </summary>
    [JsonPropertyName("parent_key_id")]
    public string? ParentKeyId { get; init; }
}

/// <summary>A new API key with its token. <c>ToString()</c> hides the token.</summary>
public sealed record ApiKeyCreated : ApiKey
{
    /// <summary>The API key. Returned only here: store it now.</summary>
    [JsonPropertyName("token")]
    public string Token { get; init; } = "";

    /// <summary>Writes the members for <c>ToString()</c>, with the token redacted.</summary>
    /// <param name="builder">The output.</param>
    /// <returns>Always true.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        if (base.PrintMembers(builder))
        {
            builder.Append(", ");
        }

        builder.Append("Token = [redacted]");
        return true;
    }
}

/// <summary>The parameters of <c>apiKeys.create</c>.</summary>
public sealed record CreateApiKeyRequest
{
    /// <summary>A name, 1 to 100 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary><c>full_access</c> or <c>sending_access</c>.</summary>
    [JsonPropertyName("permission")]
    public string? Permission { get; init; }

    /// <summary>Limit a <c>sending_access</c> key to one domain.</summary>
    [JsonPropertyName("domain_id")]
    public string? DomainId { get; init; }

    /// <summary><c>live</c> or <c>test</c>.</summary>
    [JsonPropertyName("mode")]
    public string? Mode { get; init; }
}
