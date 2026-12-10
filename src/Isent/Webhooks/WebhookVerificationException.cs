using System;

namespace Isent;

/// <summary>Why a webhook did not verify.</summary>
public enum WebhookVerificationReason
{
    /// <summary><c>webhook-id</c>, <c>webhook-timestamp</c> or <c>webhook-signature</c> is missing.</summary>
    MissingHeaders,

    /// <summary><c>webhook-timestamp</c> is not Unix seconds.</summary>
    InvalidTimestamp,

    /// <summary>The timestamp is older than the tolerance.</summary>
    TimestampTooOld,

    /// <summary>The timestamp is further in the future than the tolerance.</summary>
    TimestampTooNew,

    /// <summary>The signing secret is not a <c>whsec_</c> secret (base64 after the prefix).</summary>
    InvalidSecret,

    /// <summary>No <c>v1</c> signature matches the payload.</summary>
    InvalidSignature,

    /// <summary>The payload is not an event (<c>{ type, created_at, data }</c>).</summary>
    InvalidPayload,
}

/// <summary>A webhook request that failed verification: answer it with 400 and do not act on it.</summary>
public class WebhookVerificationException : Exception
{
    /// <summary>Creates an error with reason <see cref="WebhookVerificationReason.InvalidSignature"/>.</summary>
    public WebhookVerificationException()
        : this(WebhookVerificationReason.InvalidSignature, "The webhook did not verify.")
    {
    }

    /// <summary>Creates an error with reason <see cref="WebhookVerificationReason.InvalidSignature"/>.</summary>
    /// <param name="message">What went wrong.</param>
    public WebhookVerificationException(string message)
        : this(WebhookVerificationReason.InvalidSignature, message)
    {
    }

    /// <summary>Creates an error with reason <see cref="WebhookVerificationReason.InvalidSignature"/>.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public WebhookVerificationException(string message, Exception innerException)
        : this(WebhookVerificationReason.InvalidSignature, message, innerException)
    {
    }

    /// <summary>Creates an error.</summary>
    /// <param name="reason">Why the webhook did not verify.</param>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public WebhookVerificationException(WebhookVerificationReason reason, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Reason = reason;
    }

    /// <summary>Why the webhook did not verify.</summary>
    public WebhookVerificationReason Reason { get; }

    /// <summary>The reason as the other isent SDKs name it: <c>missing_headers</c>, <c>invalid_signature</c> ...</summary>
    public string ReasonCode => Reason switch
    {
        WebhookVerificationReason.MissingHeaders => "missing_headers",
        WebhookVerificationReason.InvalidTimestamp => "invalid_timestamp",
        WebhookVerificationReason.TimestampTooOld => "timestamp_too_old",
        WebhookVerificationReason.TimestampTooNew => "timestamp_too_new",
        WebhookVerificationReason.InvalidSecret => "invalid_secret",
        WebhookVerificationReason.InvalidPayload => "invalid_payload",
        _ => "invalid_signature",
    };
}
