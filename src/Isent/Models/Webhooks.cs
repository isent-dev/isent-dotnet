using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A webhook endpoint.</summary>
public record Webhook : IsentModel
{
    /// <summary>Always <c>webhook</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "webhook";

    /// <summary>Unique id, starts with <c>wh_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The URL events are posted to.</summary>
    [JsonPropertyName("url")]
    public string Url { get; init; } = "";

    /// <summary>The description.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>The event types it receives (see <see cref="WebhookEventTypes"/>).</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<string> Events { get; init; } = Array.Empty<string>();

    /// <summary><c>enabled</c> or <c>disabled</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>Start of the current run of failed deliveries; null when healthy.</summary>
    [JsonPropertyName("failing_since")]
    public DateTimeOffset? FailingSince { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>A webhook endpoint with its signing secret. <c>ToString()</c> hides the secret.</summary>
public sealed record WebhookWithSecret : Webhook
{
    /// <summary>The signing secret, <c>whsec_...</c>, shown only by create and rotate-secret: store it now.</summary>
    [JsonPropertyName("signing_secret")]
    public string SigningSecret { get; init; } = "";

    /// <summary>Writes the members for <c>ToString()</c>, with the secret redacted.</summary>
    /// <param name="builder">The output.</param>
    /// <returns>Always true.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        if (base.PrintMembers(builder))
        {
            builder.Append(", ");
        }

        builder.Append("SigningSecret = [redacted]");
        return true;
    }
}

/// <summary>One delivery of an event to a webhook endpoint.</summary>
public sealed record WebhookDelivery : IsentModel
{
    /// <summary>Always <c>webhook_delivery</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "webhook_delivery";

    /// <summary>Unique id, starts with <c>whd_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The endpoint's id.</summary>
    [JsonPropertyName("webhook_id")]
    public string WebhookId { get; init; } = "";

    /// <summary>Sent as <c>webhook-id</c>; the same on every retry and replay.</summary>
    [JsonPropertyName("event_id")]
    public string EventId { get; init; } = "";

    /// <summary>The event type.</summary>
    [JsonPropertyName("event_type")]
    public string EventType { get; init; } = "";

    /// <summary><c>pending</c>, <c>retrying</c>, <c>succeeded</c> or <c>failed</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>The attempt number.</summary>
    [JsonPropertyName("attempt")]
    public int Attempt { get; init; }

    /// <summary>The endpoint's HTTP status, once it answered.</summary>
    [JsonPropertyName("response_status")]
    public int? ResponseStatus { get; init; }

    /// <summary>The start of the endpoint's answer.</summary>
    [JsonPropertyName("response_body")]
    public string? ResponseBody { get; init; }

    /// <summary>How long the endpoint took, in milliseconds.</summary>
    [JsonPropertyName("duration_ms")]
    public long? DurationMs { get; init; }

    /// <summary>When the next attempt is due.</summary>
    [JsonPropertyName("next_attempt_at")]
    public DateTimeOffset? NextAttemptAt { get; init; }

    /// <summary>When the last attempt was made.</summary>
    [JsonPropertyName("last_attempt_at")]
    public DateTimeOffset? LastAttemptAt { get; init; }

    /// <summary>When the delivery was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>The event as delivered (<c>type</c>, <c>created_at</c>, <c>data</c>), keys as sent.</summary>
    [JsonPropertyName("payload")]
    public IReadOnlyDictionary<string, JsonElement> Payload { get; init; } = new Dictionary<string, JsonElement>();
}

/// <summary>The parameters of <c>webhooks.create</c>.</summary>
public sealed record CreateWebhookRequest
{
    /// <summary>The URL to post events to.</summary>
    [JsonPropertyName("url")]
    public required string Url { get; init; }

    /// <summary>The event types to receive (see <see cref="WebhookEventTypes"/>).</summary>
    [JsonPropertyName("events")]
    public required IReadOnlyList<string> Events { get; init; }

    /// <summary>A description, up to 200 characters.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }
}

/// <summary>The parameters of <c>webhooks.update</c>. Properties left unset are not changed.</summary>
public sealed record UpdateWebhookRequest
{
    /// <summary>The URL to post events to.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>The event types to receive, replacing the current ones.</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<string>? Events { get; init; }

    /// <summary>A description, up to 200 characters; set to null to clear it.</summary>
    [JsonPropertyName("description")]
    public Optional<string?> Description { get; init; }

    /// <summary><c>enabled</c> or <c>disabled</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }
}

/// <summary>The parameters of <c>webhooks.test</c>.</summary>
public sealed record TestWebhookRequest
{
    /// <summary>The event type to synthesize (see <see cref="WebhookEventTypes"/>); defaults to the endpoint's first subscribed event.</summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }
}

/// <summary>The query of <c>webhooks.deliveries.list</c>.</summary>
public sealed record ListWebhookDeliveriesRequest : PageRequest;
