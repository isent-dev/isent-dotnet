using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A tag on an email, for filtering and webhooks.</summary>
/// <param name="Name">The tag's name.</param>
/// <param name="Value">The tag's value.</param>
public sealed record EmailTag(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("value")] string Value);

/// <summary>
/// An email to send. <see cref="To"/> is always required. <see cref="From"/> and <see cref="Subject"/> are required
/// unless a published template supplies them, and the content needs <see cref="Html"/>, <see cref="Text"/> or a
/// <see cref="Template"/>.
/// </summary>
public sealed record SendEmailRequest
{
    /// <summary>The sender, <c>Name &lt;address@your-domain&gt;</c>. The domain must be verified.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>One address or up to 50.</summary>
    [JsonPropertyName("to")]
    public required AddressList To { get; init; }

    /// <summary>Copy recipients: one address or up to 50.</summary>
    [JsonPropertyName("cc")]
    public AddressList? Cc { get; init; }

    /// <summary>Blind copy recipients: one address or up to 50.</summary>
    [JsonPropertyName("bcc")]
    public AddressList? Bcc { get; init; }

    /// <summary>Reply-to addresses: one or up to 50.</summary>
    [JsonPropertyName("reply_to")]
    public AddressList? ReplyTo { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>Up to 50 tags.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<EmailTag>? Tags { get; init; }

    /// <summary>Custom email headers; names are sent as written.</summary>
    [JsonPropertyName("headers")]
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>Files to attach; see <see cref="Attachment"/>.</summary>
    [JsonPropertyName("attachments")]
    public IReadOnlyList<Attachment>? Attachments { get; init; }

    /// <summary>
    /// When to send: ISO 8601 (such as <c>DateTimeOffset.UtcNow.AddHours(1).ToString("O")</c>) or natural language
    /// (<c>in 1 hour</c>), up to 30 days ahead. Omit to send now.
    /// </summary>
    [JsonPropertyName("scheduled_at")]
    public string? ScheduledAt { get; init; }

    /// <summary>A published template to render, with its variables.</summary>
    [JsonPropertyName("template")]
    public EmailTemplate? Template { get; init; }
}

/// <summary>
/// An email of a batch (<c>emails.batch</c>): a <see cref="SendEmailRequest"/> without attachments and without
/// scheduling, which the API refuses in a batch. <see cref="To"/> is always required. <see cref="From"/> and
/// <see cref="Subject"/> are required unless a published template supplies them, and the content needs
/// <see cref="Html"/>, <see cref="Text"/> or a <see cref="Template"/>.
/// </summary>
public sealed record BatchEmailRequest
{
    /// <summary>The sender, <c>Name &lt;address@your-domain&gt;</c>. The domain must be verified.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>One address or up to 50.</summary>
    [JsonPropertyName("to")]
    public required AddressList To { get; init; }

    /// <summary>Copy recipients: one address or up to 50.</summary>
    [JsonPropertyName("cc")]
    public AddressList? Cc { get; init; }

    /// <summary>Blind copy recipients: one address or up to 50.</summary>
    [JsonPropertyName("bcc")]
    public AddressList? Bcc { get; init; }

    /// <summary>Reply-to addresses: one or up to 50.</summary>
    [JsonPropertyName("reply_to")]
    public AddressList? ReplyTo { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>Up to 50 tags.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<EmailTag>? Tags { get; init; }

    /// <summary>Custom email headers; names are sent as written.</summary>
    [JsonPropertyName("headers")]
    public IReadOnlyDictionary<string, string>? Headers { get; init; }

    /// <summary>A published template to render, with its variables.</summary>
    [JsonPropertyName("template")]
    public EmailTemplate? Template { get; init; }
}

/// <summary>The template of an email.</summary>
public sealed record EmailTemplate
{
    /// <summary>The template's id or alias. Sends use its published version.</summary>
    [JsonPropertyName("id")]
    public required string Id { get; init; }

    /// <summary>Values for the template's variables (strings, numbers, booleans or null); keys are sent as written.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyDictionary<string, object?>? Variables { get; init; }
}

/// <summary>The answer to <c>emails.send</c>.</summary>
public sealed record SendEmailResponse : IsentModel
{
    /// <summary>The email's id, starts with <c>em_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";
}

/// <summary>The answer to <c>emails.batch</c>.</summary>
public sealed record SendBatchResponse : IsentModel
{
    /// <summary>One id per email, in request order.</summary>
    [JsonPropertyName("data")]
    public IReadOnlyList<SendEmailResponse> Data { get; init; } = Array.Empty<SendEmailResponse>();
}

/// <summary>An email, without its content (lists, reschedule and cancel).</summary>
public record Email : IsentModel
{
    /// <summary>Always <c>email</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "email";

    /// <summary>Unique id, starts with <c>em_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string From { get; init; } = "";

    /// <summary>The recipients.</summary>
    [JsonPropertyName("to")]
    public IReadOnlyList<string> To { get; init; } = Array.Empty<string>();

    /// <summary>The copy recipients.</summary>
    [JsonPropertyName("cc")]
    public IReadOnlyList<string> Cc { get; init; } = Array.Empty<string>();

    /// <summary>The blind copy recipients.</summary>
    [JsonPropertyName("bcc")]
    public IReadOnlyList<string> Bcc { get; init; } = Array.Empty<string>();

    /// <summary>The reply-to addresses.</summary>
    [JsonPropertyName("reply_to")]
    public IReadOnlyList<string> ReplyTo { get; init; } = Array.Empty<string>();

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The tags.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<EmailTag> Tags { get; init; } = Array.Empty<EmailTag>();

    /// <summary>The attachments' metadata.</summary>
    [JsonPropertyName("attachments")]
    public IReadOnlyList<EmailAttachment> Attachments { get; init; } = Array.Empty<EmailAttachment>();

    /// <summary>
    /// <c>queued</c>, <c>scheduled</c>, <c>sent</c>, <c>delivered</c>, <c>delivery_delayed</c>, <c>opened</c>,
    /// <c>clicked</c>, <c>bounced</c>, <c>complained</c>, <c>suppressed</c>, <c>failed</c> or <c>canceled</c>.
    /// </summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>
    /// The latest delivery event, the same as <see cref="Status"/>: <c>queued</c>, <c>scheduled</c>, <c>sent</c>,
    /// <c>delivered</c>, <c>delivery_delayed</c>, <c>opened</c>, <c>clicked</c>, <c>bounced</c>, <c>complained</c>,
    /// <c>suppressed</c>, <c>failed</c> or <c>canceled</c>.
    /// </summary>
    [JsonPropertyName("last_event")]
    public string LastEvent { get; init; } = "";

    /// <summary>The broadcast that sent it, if any.</summary>
    [JsonPropertyName("broadcast_id")]
    public string? BroadcastId { get; init; }

    /// <summary>The template it was rendered from, if any.</summary>
    [JsonPropertyName("template_id")]
    public string? TemplateId { get; init; }

    /// <summary>When the email was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it is scheduled to send.</summary>
    [JsonPropertyName("scheduled_at")]
    public DateTimeOffset? ScheduledAt { get; init; }

    /// <summary>When it was sent.</summary>
    [JsonPropertyName("sent_at")]
    public DateTimeOffset? SentAt { get; init; }

    /// <summary>Why the email failed or was not sent.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }
}

/// <summary>An email with its content and delivery events.</summary>
public sealed record EmailDetail : Email
{
    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>Delivery events, oldest first.</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<EmailEvent> Events { get; init; } = Array.Empty<EmailEvent>();
}

/// <summary>An attachment's metadata (the content is not returned).</summary>
public sealed record EmailAttachment
{
    /// <summary>The file name.</summary>
    [JsonPropertyName("filename")]
    public string Filename { get; init; } = "";

    /// <summary>The MIME type.</summary>
    [JsonPropertyName("contentType")]
    public string ContentType { get; init; } = "";

    /// <summary>The inline Content-ID, when supplied on send.</summary>
    [JsonPropertyName("content_id")]
    public string? ContentId { get; init; }

    /// <summary>The size in bytes.</summary>
    [JsonPropertyName("size")]
    public long Size { get; init; }
}

/// <summary>A delivery event of an email.</summary>
public sealed record EmailEvent
{
    /// <summary>
    /// <c>scheduled</c>, <c>sent</c>, <c>delivered</c>, <c>delivery_delayed</c>, <c>opened</c>, <c>clicked</c>,
    /// <c>bounced</c>, <c>complained</c>, <c>suppressed</c>, <c>failed</c>, <c>received</c> or <c>canceled</c>.
    /// </summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = "";

    /// <summary>When it happened.</summary>
    [JsonPropertyName("occurred_at")]
    public DateTimeOffset OccurredAt { get; init; }

    /// <summary>Event details (bounce type and diagnostic, clicked link, user agent ...), keys as the API sends them.</summary>
    [JsonPropertyName("data")]
    public IReadOnlyDictionary<string, JsonElement> Data { get; init; } = new Dictionary<string, JsonElement>();
}

/// <summary>The query of <c>emails.list</c>.</summary>
public sealed record ListEmailsRequest : PageRequest;

/// <summary>The parameters of <c>emails.update</c>: reschedule a scheduled email.</summary>
public sealed record UpdateEmailRequest
{
    /// <summary>The new send time: ISO 8601 or natural language (<c>in 1 hour</c>).</summary>
    [JsonPropertyName("scheduled_at")]
    public required string ScheduledAt { get; init; }
}
