using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>Every webhook event type isent sends (17).</summary>
public static class WebhookEventTypes
{
    /// <summary>Handed to the recipient's mail server.</summary>
    public const string EmailSent = "email.sent";

    /// <summary>Accepted by the recipient's mail server.</summary>
    public const string EmailDelivered = "email.delivered";

    /// <summary>Delivery is taking longer; the email is still being retried (soft bounces too).</summary>
    public const string EmailDeliveryDelayed = "email.delivery_delayed";

    /// <summary>Permanently rejected; the address is suppressed.</summary>
    public const string EmailBounced = "email.bounced";

    /// <summary>Marked as spam; the address is suppressed.</summary>
    public const string EmailComplained = "email.complained";

    /// <summary>Opened (open tracking on).</summary>
    public const string EmailOpened = "email.opened";

    /// <summary>A link was clicked (click tracking on).</summary>
    public const string EmailClicked = "email.clicked";

    /// <summary>Recipients were skipped because they are suppressed.</summary>
    public const string EmailSuppressed = "email.suppressed";

    /// <summary>An inbound email was received and parsed.</summary>
    public const string EmailReceived = "email.received";

    /// <summary>Accepted for sending later.</summary>
    public const string EmailScheduled = "email.scheduled";

    /// <summary>Could not be sent.</summary>
    public const string EmailFailed = "email.failed";

    /// <summary>A domain was added.</summary>
    public const string DomainCreated = "domain.created";

    /// <summary>A domain changed: its status after a check, or its settings.</summary>
    public const string DomainUpdated = "domain.updated";

    /// <summary>A domain was deleted.</summary>
    public const string DomainDeleted = "domain.deleted";

    /// <summary>A contact was created.</summary>
    public const string ContactCreated = "contact.created";

    /// <summary>A contact changed, unsubscribed or changed topics.</summary>
    public const string ContactUpdated = "contact.updated";

    /// <summary>A contact was deleted.</summary>
    public const string ContactDeleted = "contact.deleted";

    /// <summary>All of them, in the order of the API reference.</summary>
    public static IReadOnlyList<string> All { get; } = new[]
    {
        EmailSent, EmailDelivered, EmailDeliveryDelayed, EmailBounced, EmailComplained, EmailOpened, EmailClicked,
        EmailSuppressed, EmailReceived, EmailScheduled, EmailFailed, DomainCreated, DomainUpdated, DomainDeleted,
        ContactCreated, ContactUpdated, ContactDeleted,
    };
}

/// <summary>
/// A verified webhook event, <c>{ type, created_at, data }</c>. Match on the subclass to read its data:
/// <code>
/// switch (evt)
/// {
///     case EmailBouncedEvent bounced: Console.WriteLine(bounced.Data.Event?.Diagnostic); break;
///     case ContactCreatedEvent created: Console.WriteLine(created.Data.Email); break;
/// }
/// </code>
/// A type this version does not know arrives as <see cref="UnknownWebhookEvent"/>.
/// </summary>
public abstract record WebhookEvent
{
    /// <summary>The event type (see <see cref="WebhookEventTypes"/>).</summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = "";

    /// <summary>When the event happened.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>A webhook event with typed data.</summary>
/// <typeparam name="TData">The type of <see cref="Data"/>.</typeparam>
public abstract record WebhookEvent<TData> : WebhookEvent
    where TData : class
{
    /// <summary>The event's data.</summary>
    [JsonPropertyName("data")]
    public TData Data { get; init; } = default!;
}

/// <summary>An event of a type this version of the SDK does not know; its data is kept as JSON.</summary>
public sealed record UnknownWebhookEvent : WebhookEvent
{
    /// <summary>The event's data, as sent.</summary>
    [JsonPropertyName("data")]
    public JsonElement Data { get; init; }
}

/// <summary><c>email.sent</c>: handed to the recipient's mail server.</summary>
public sealed record EmailSentEvent : WebhookEvent<EmailEventData>;

/// <summary><c>email.delivered</c>: accepted by the recipient's mail server.</summary>
public sealed record EmailDeliveredEvent : WebhookEvent<EmailDeliveredData>;

/// <summary><c>email.delivery_delayed</c>: still being retried; soft (transient) bounces arrive as this event.</summary>
public sealed record EmailDeliveryDelayedEvent : WebhookEvent<EmailDeliveryDelayedData>;

/// <summary><c>email.bounced</c>: permanently rejected; the address is suppressed.</summary>
public sealed record EmailBouncedEvent : WebhookEvent<EmailBouncedData>;

/// <summary><c>email.complained</c>: marked as spam; the address is suppressed.</summary>
public sealed record EmailComplainedEvent : WebhookEvent<EmailComplainedData>;

/// <summary><c>email.opened</c>: opened (open tracking on).</summary>
public sealed record EmailOpenedEvent : WebhookEvent<EmailOpenedData>;

/// <summary><c>email.clicked</c>: a link was clicked (click tracking on).</summary>
public sealed record EmailClickedEvent : WebhookEvent<EmailClickedData>;

/// <summary><c>email.suppressed</c>: recipients were skipped because they are suppressed.</summary>
public sealed record EmailSuppressedEvent : WebhookEvent<EmailSuppressedData>;

/// <summary><c>email.received</c>: an inbound email was received and parsed.</summary>
public sealed record EmailReceivedEvent : WebhookEvent<EmailReceivedData>;

/// <summary><c>email.scheduled</c>: accepted for sending later.</summary>
public sealed record EmailScheduledEvent : WebhookEvent<EmailScheduledData>;

/// <summary><c>email.failed</c>: could not be sent.</summary>
public sealed record EmailFailedEvent : WebhookEvent<EmailFailedData>;

/// <summary><c>domain.created</c>: a domain was added.</summary>
public sealed record DomainCreatedEvent : WebhookEvent<Domain>;

/// <summary><c>domain.updated</c>: a domain changed (its status after a check, or its settings).</summary>
public sealed record DomainUpdatedEvent : WebhookEvent<Domain>;

/// <summary><c>domain.deleted</c>: a domain was deleted.</summary>
public sealed record DomainDeletedEvent : WebhookEvent<Domain>;

/// <summary><c>contact.created</c>: a contact was created.</summary>
public sealed record ContactCreatedEvent : WebhookEvent<Contact>;

/// <summary><c>contact.updated</c>: a contact changed, unsubscribed or changed topics.</summary>
public sealed record ContactUpdatedEvent : WebhookEvent<Contact>;

/// <summary><c>contact.deleted</c>: a contact was deleted.</summary>
public sealed record ContactDeletedEvent : WebhookEvent<Contact>;

/// <summary>What every <c>email.*</c> event but <c>email.received</c> carries.</summary>
public record EmailEventData
{
    /// <summary>The email's id.</summary>
    [JsonPropertyName("email_id")]
    public string EmailId { get; init; } = "";

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string From { get; init; } = "";

    /// <summary>The recipients.</summary>
    [JsonPropertyName("to")]
    public IReadOnlyList<string> To { get; init; } = Array.Empty<string>();

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The email's tags.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<EmailTag> Tags { get; init; } = Array.Empty<EmailTag>();

    /// <summary>The broadcast that sent it, if any.</summary>
    [JsonPropertyName("broadcast_id")]
    public string? BroadcastId { get; init; }

    /// <summary>When the email was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>The data of <c>email.delivered</c>.</summary>
public sealed record EmailDeliveredData : EmailEventData
{
    /// <summary>The delivery report.</summary>
    [JsonPropertyName("event")]
    public DeliveryReport? Event { get; init; }
}

/// <summary>The data of <c>email.delivery_delayed</c>.</summary>
public sealed record EmailDeliveryDelayedData : EmailEventData
{
    /// <summary>The delay report, or a soft (transient) bounce.</summary>
    [JsonPropertyName("event")]
    public DelayReport? Event { get; init; }
}

/// <summary>The data of <c>email.bounced</c>.</summary>
public sealed record EmailBouncedData : EmailEventData
{
    /// <summary>The bounce report; <c>email.bounced</c> always means a permanent bounce.</summary>
    [JsonPropertyName("event")]
    public BounceReport? Event { get; init; }
}

/// <summary>The data of <c>email.complained</c>.</summary>
public sealed record EmailComplainedData : EmailEventData
{
    /// <summary>The complaint report.</summary>
    [JsonPropertyName("event")]
    public ComplaintReport? Event { get; init; }
}

/// <summary>The data of <c>email.opened</c>.</summary>
public sealed record EmailOpenedData : EmailEventData
{
    /// <summary>The open.</summary>
    [JsonPropertyName("event")]
    public OpenReport? Event { get; init; }
}

/// <summary>The data of <c>email.clicked</c>.</summary>
public sealed record EmailClickedData : EmailEventData
{
    /// <summary>The click.</summary>
    [JsonPropertyName("event")]
    public ClickReport? Event { get; init; }
}

/// <summary>The data of <c>email.suppressed</c>.</summary>
public sealed record EmailSuppressedData : EmailEventData
{
    /// <summary>Recipients left out because they are on the suppression list.</summary>
    [JsonPropertyName("recipients")]
    public IReadOnlyList<string> Recipients { get; init; } = Array.Empty<string>();
}

/// <summary>The data of <c>email.scheduled</c>.</summary>
public sealed record EmailScheduledData : EmailEventData
{
    /// <summary>When the email will be sent.</summary>
    [JsonPropertyName("scheduled_at")]
    public DateTimeOffset ScheduledAt { get; init; }
}

/// <summary>The data of <c>email.failed</c>.</summary>
public sealed record EmailFailedData : EmailEventData
{
    /// <summary>Why the transport refused it.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    /// <summary>The rejection report.</summary>
    [JsonPropertyName("event")]
    public FailureReport? Event { get; init; }
}

/// <summary>The data of <c>email.received</c>.</summary>
public sealed record EmailReceivedData
{
    /// <summary>The stored inbound email.</summary>
    [JsonPropertyName("email_id")]
    public string EmailId { get; init; } = "";

    /// <summary>The inbox it was filed in, if any.</summary>
    [JsonPropertyName("inbox_id")]
    public string? InboxId { get; init; }

    /// <summary>The thread it belongs to, if any.</summary>
    [JsonPropertyName("thread_id")]
    public string? ThreadId { get; init; }

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string From { get; init; } = "";

    /// <summary>The recipients.</summary>
    [JsonPropertyName("to")]
    public IReadOnlyList<string> To { get; init; } = Array.Empty<string>();

    /// <summary>The copy recipients.</summary>
    [JsonPropertyName("cc")]
    public IReadOnlyList<string> Cc { get; init; } = Array.Empty<string>();

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The Message-ID header.</summary>
    [JsonPropertyName("message_id")]
    public string? MessageId { get; init; }

    /// <summary>The attachments' metadata.</summary>
    [JsonPropertyName("attachments")]
    public IReadOnlyList<InboundAttachment> Attachments { get; init; } = Array.Empty<InboundAttachment>();

    /// <summary>When isent received it.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }
}

/// <summary>An attachment of an inbound email.</summary>
public sealed record InboundAttachment
{
    /// <summary>The file name.</summary>
    [JsonPropertyName("filename")]
    public string Filename { get; init; } = "";

    /// <summary>The MIME type.</summary>
    [JsonPropertyName("content_type")]
    public string ContentType { get; init; } = "";

    /// <summary>The size in bytes.</summary>
    [JsonPropertyName("size")]
    public long Size { get; init; }
}

/// <summary>A bounce report. Its keys are camelCase on the wire, as the mail transport sent them.</summary>
public record BounceReport
{
    /// <summary>Such as <c>Permanent</c> or <c>Transient</c>.</summary>
    [JsonPropertyName("bounceType")]
    public string? BounceType { get; init; }

    /// <summary>Such as <c>General</c> or <c>NoEmail</c>.</summary>
    [JsonPropertyName("bounceSubType")]
    public string? BounceSubType { get; init; }

    /// <summary>The recipients this report is about.</summary>
    [JsonPropertyName("recipients")]
    public IReadOnlyList<string>? Recipients { get; init; }

    /// <summary>The receiving server's answer, such as <c>550 5.1.1 user unknown</c>.</summary>
    [JsonPropertyName("diagnostic")]
    public string? Diagnostic { get; init; }
}

/// <summary>A delay report, or a soft (transient) bounce.</summary>
public sealed record DelayReport : BounceReport
{
    /// <summary>The kind of delay.</summary>
    [JsonPropertyName("delayType")]
    public string? DelayType { get; init; }

    /// <summary>When delivery stops being retried.</summary>
    [JsonPropertyName("expiresAt")]
    public string? ExpiresAt { get; init; }
}

/// <summary>A delivery report.</summary>
public sealed record DeliveryReport
{
    /// <summary>The receiving server's answer.</summary>
    [JsonPropertyName("smtpResponse")]
    public string? SmtpResponse { get; init; }

    /// <summary>The recipients this report is about.</summary>
    [JsonPropertyName("recipients")]
    public IReadOnlyList<string>? Recipients { get; init; }
}

/// <summary>A complaint report.</summary>
public sealed record ComplaintReport
{
    /// <summary>The recipients this report is about.</summary>
    [JsonPropertyName("recipients")]
    public IReadOnlyList<string>? Recipients { get; init; }

    /// <summary>The complaint's feedback type.</summary>
    [JsonPropertyName("feedbackType")]
    public string? FeedbackType { get; init; }
}

/// <summary>An open.</summary>
public record OpenReport
{
    /// <summary>The reader's user agent.</summary>
    [JsonPropertyName("userAgent")]
    public string? UserAgent { get; init; }

    /// <summary>The reader's IP address.</summary>
    [JsonPropertyName("ipAddress")]
    public string? IpAddress { get; init; }
}

/// <summary>A click.</summary>
public sealed record ClickReport : OpenReport
{
    /// <summary>The link clicked.</summary>
    [JsonPropertyName("link")]
    public string? Link { get; init; }
}

/// <summary>A rejection report.</summary>
public sealed record FailureReport
{
    /// <summary>Why the transport refused the email.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}
