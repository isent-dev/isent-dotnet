using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Isent.Internal;

namespace Isent;

/// <summary>The query of <c>receivedEmails.list</c>.</summary>
public sealed record ListReceivedEmailsRequest : PageRequest
{
    /// <summary>Match the exact envelope recipient, ignoring case.</summary>
    [JsonPropertyName("recipient")]
    public string? Recipient { get; init; }

    /// <summary>Match text in the sender, subject or plain-text body, ignoring case.</summary>
    [JsonPropertyName("query")]
    public string? Query { get; init; }

    /// <summary>Only messages for this receiving domain.</summary>
    [JsonPropertyName("domain_id")]
    public string? DomainId { get; init; }
}

/// <summary>A received message without its body or attachments.</summary>
public record ReceivedEmail : IsentModel
{
    /// <summary>Always <c>email</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "email";

    /// <summary>The received email's id.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>Always <c>inbound</c>.</summary>
    [JsonPropertyName("direction")]
    public string Direction { get; init; } = "inbound";

    /// <summary>The receiving domain's id, when available.</summary>
    [JsonPropertyName("domain_id")]
    public string? DomainId { get; init; }

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string From { get; init; } = "";

    /// <summary>The recipients.</summary>
    [JsonPropertyName("to")]
    public IReadOnlyList<string> To { get; init; } = Array.Empty<string>();

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The SMTP envelope recipient, when available.</summary>
    [JsonPropertyName("envelope_recipient")]
    public string? EnvelopeRecipient { get; init; }

    /// <summary>When the message arrived.</summary>
    [JsonPropertyName("received_at")]
    public DateTimeOffset ReceivedAt { get; init; }
}

/// <summary>A received message with its parsed content and attachment metadata.</summary>
public sealed record ReceivedEmailDetail : ReceivedEmail
{
    /// <summary>The copy recipients.</summary>
    [JsonPropertyName("cc")]
    public IReadOnlyList<string> Cc { get; init; } = Array.Empty<string>();

    /// <summary>The reply-to addresses.</summary>
    [JsonPropertyName("reply_to")]
    public IReadOnlyList<string> ReplyTo { get; init; } = Array.Empty<string>();

    /// <summary>The plain-text body, if present.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>The HTML body, if present. Treat it as untrusted content.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The parsed message headers.</summary>
    [JsonPropertyName("headers")]
    public IReadOnlyDictionary<string, string> Headers { get; init; } = new Dictionary<string, string>();

    /// <summary>Look up a message header by name, ignoring case.</summary>
    /// <param name="name">The header name.</param>
    /// <returns>The header value, or null when absent.</returns>
    public string? Header(string name) => IsentHttp.Find(Headers, name);

    /// <summary>The Message-ID header.</summary>
    [JsonPropertyName("message_id")]
    public string? MessageId { get; init; }

    /// <summary>The In-Reply-To header.</summary>
    [JsonPropertyName("in_reply_to")]
    public string? InReplyTo { get; init; }

    /// <summary>The error processing this message, if any.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }

    /// <summary>Attachment metadata. Download available files separately.</summary>
    [JsonPropertyName("attachments")]
    public IReadOnlyList<ReceivedEmailAttachment> Attachments { get; init; } = Array.Empty<ReceivedEmailAttachment>();
}

/// <summary>Metadata for a file attached to a received email.</summary>
public sealed record ReceivedEmailAttachment : IsentModel
{
    /// <summary>The attachment id for downloads, when available.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>The sender's filename. Treat it as untrusted input.</summary>
    [JsonPropertyName("filename")]
    public string Filename { get; init; } = "";

    /// <summary>The reported media type.</summary>
    [JsonPropertyName("content_type")]
    public string ContentType { get; init; } = "";

    /// <summary>Size in bytes.</summary>
    [JsonPropertyName("size")]
    public long Size { get; init; }

    /// <summary>The Content-ID header, if present.</summary>
    [JsonPropertyName("content_id")]
    public string? ContentId { get; init; }

    /// <summary>The disposition, such as <c>attachment</c> or <c>inline</c>.</summary>
    [JsonPropertyName("disposition")]
    public string? Disposition { get; init; }

    /// <summary>Whether the file has storage metadata. An expired or deleted file can still return 404.</summary>
    [JsonPropertyName("available")]
    public bool Available { get; init; }
}

/// <summary>An inbound file, buffered in memory. See <see cref="IsentModel.Response"/> for the response headers.</summary>
/// <param name="Content">The original attachment bytes.</param>
public sealed record AttachmentDownload(ReadOnlyMemory<byte> Content) : IsentModel;
