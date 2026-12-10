using System;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A broadcast: one email sent to a segment.</summary>
public sealed record Broadcast : IsentModel
{
    /// <summary>Always <c>broadcast</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "broadcast";

    /// <summary>Unique id, starts with <c>bc_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The broadcast's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The audience segment; null sends to every contact.</summary>
    [JsonPropertyName("segment_id")]
    public string? SegmentId { get; init; }

    /// <summary>Only contacts subscribed to this topic receive it.</summary>
    [JsonPropertyName("topic_id")]
    public string? TopicId { get; init; }

    /// <summary>The template it renders, if any.</summary>
    [JsonPropertyName("template_id")]
    public string? TemplateId { get; init; }

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The reply-to address.</summary>
    [JsonPropertyName("reply_to")]
    public string? ReplyTo { get; init; }

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The preview text.</summary>
    [JsonPropertyName("preview_text")]
    public string? PreviewText { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary><c>draft</c>, <c>scheduled</c>, <c>held</c>, <c>sending</c>, <c>sent</c> or <c>canceled</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>How many recipients it went to, once sending.</summary>
    [JsonPropertyName("recipient_count")]
    public int? RecipientCount { get; init; }

    /// <summary>When it is scheduled to send.</summary>
    [JsonPropertyName("scheduled_at")]
    public DateTimeOffset? ScheduledAt { get; init; }

    /// <summary>When it was sent.</summary>
    [JsonPropertyName("sent_at")]
    public DateTimeOffset? SentAt { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The parameters of <c>broadcasts.create</c>: a draft.</summary>
public sealed record CreateBroadcastRequest
{
    /// <summary>The name, 1 to 120 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>The audience segment; leave unset to send to every contact.</summary>
    [JsonPropertyName("segment_id")]
    public string? SegmentId { get; init; }

    /// <summary>Limit to contacts subscribed to this topic.</summary>
    [JsonPropertyName("topic_id")]
    public string? TopicId { get; init; }

    /// <summary>A template to render.</summary>
    [JsonPropertyName("template_id")]
    public string? TemplateId { get; init; }

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The reply-to address.</summary>
    [JsonPropertyName("reply_to")]
    public string? ReplyTo { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>The preview text, up to 200 characters.</summary>
    [JsonPropertyName("preview_text")]
    public string? PreviewText { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }
}

/// <summary>The parameters of <c>broadcasts.update</c> (drafts only). Properties left unset are not changed.</summary>
public sealed record UpdateBroadcastRequest
{
    /// <summary>The name, 1 to 120 characters.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The audience segment; set to null to send to every contact.</summary>
    [JsonPropertyName("segment_id")]
    public Optional<string?> SegmentId { get; init; }

    /// <summary>Limit to contacts subscribed to this topic; set to null to remove the limit.</summary>
    [JsonPropertyName("topic_id")]
    public Optional<string?> TopicId { get; init; }

    /// <summary>A template to render; set to null to remove it.</summary>
    [JsonPropertyName("template_id")]
    public Optional<string?> TemplateId { get; init; }

    /// <summary>The sender; set to null to clear it.</summary>
    [JsonPropertyName("from")]
    public Optional<string?> From { get; init; }

    /// <summary>The reply-to address; set to null to clear it.</summary>
    [JsonPropertyName("reply_to")]
    public Optional<string?> ReplyTo { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>The preview text; set to null to clear it.</summary>
    [JsonPropertyName("preview_text")]
    public Optional<string?> PreviewText { get; init; }

    /// <summary>The HTML body; set to null to clear it.</summary>
    [JsonPropertyName("html")]
    public Optional<string?> Html { get; init; }

    /// <summary>The plain-text body; set to null to clear it.</summary>
    [JsonPropertyName("text")]
    public Optional<string?> Text { get; init; }
}

/// <summary>The parameters of <c>broadcasts.send</c>.</summary>
public sealed record SendBroadcastRequest
{
    /// <summary>When to send: ISO 8601 or natural language (<c>in 1 hour</c>). Leave unset to send now.</summary>
    [JsonPropertyName("scheduled_at")]
    public string? ScheduledAt { get; init; }
}

/// <summary>The query of <c>broadcasts.list</c>.</summary>
public sealed record ListBroadcastsRequest : PageRequest;
