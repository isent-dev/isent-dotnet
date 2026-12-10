using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Isent.Internal;

namespace Isent;

/// <summary>
/// Verifies webhook requests (Standard Webhooks): the <c>webhook-signature</c> must be an HMAC-SHA256 of
/// <c>{webhook-id}.{webhook-timestamp}.{body}</c> with your endpoint's secret, and the timestamp within the tolerance
/// (5 minutes by default). Thread-safe; create one per secret and reuse it.
/// <code>
/// var verifier = new WebhookVerifier("whsec_...");
/// WebhookEvent evt = verifier.VerifyHeaders(body, name => request.Headers[name]);
/// </code>
/// Pass the raw request body exactly as received: parsing and re-serializing it changes the bytes.
/// </summary>
public sealed class WebhookVerifier
{
    /// <summary>The default tolerance between the timestamp and now: 5 minutes.</summary>
    public static readonly TimeSpan DefaultTolerance = TimeSpan.FromMinutes(5);

    private const string SecretPrefix = "whsec_";
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private static readonly Dictionary<string, Type> EventTypes = new(StringComparer.Ordinal)
    {
        [WebhookEventTypes.EmailSent] = typeof(EmailSentEvent),
        [WebhookEventTypes.EmailDelivered] = typeof(EmailDeliveredEvent),
        [WebhookEventTypes.EmailDeliveryDelayed] = typeof(EmailDeliveryDelayedEvent),
        [WebhookEventTypes.EmailBounced] = typeof(EmailBouncedEvent),
        [WebhookEventTypes.EmailComplained] = typeof(EmailComplainedEvent),
        [WebhookEventTypes.EmailOpened] = typeof(EmailOpenedEvent),
        [WebhookEventTypes.EmailClicked] = typeof(EmailClickedEvent),
        [WebhookEventTypes.EmailSuppressed] = typeof(EmailSuppressedEvent),
        [WebhookEventTypes.EmailReceived] = typeof(EmailReceivedEvent),
        [WebhookEventTypes.EmailScheduled] = typeof(EmailScheduledEvent),
        [WebhookEventTypes.EmailFailed] = typeof(EmailFailedEvent),
        [WebhookEventTypes.DomainCreated] = typeof(DomainCreatedEvent),
        [WebhookEventTypes.DomainUpdated] = typeof(DomainUpdatedEvent),
        [WebhookEventTypes.DomainDeleted] = typeof(DomainDeletedEvent),
        [WebhookEventTypes.ContactCreated] = typeof(ContactCreatedEvent),
        [WebhookEventTypes.ContactUpdated] = typeof(ContactUpdatedEvent),
        [WebhookEventTypes.ContactDeleted] = typeof(ContactDeletedEvent),
    };

    private readonly byte[] _key;

    /// <summary>A verifier for one endpoint's signing secret.</summary>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">How far the timestamp may be from now, either way; default 5 minutes.</param>
    /// <exception cref="WebhookVerificationException">The secret is not a <c>whsec_</c> secret (reason <see cref="WebhookVerificationReason.InvalidSecret"/>).</exception>
    public WebhookVerifier(string secret, TimeSpan? tolerance = null)
    {
        _key = SecretBytes(secret);
        Tolerance = tolerance ?? DefaultTolerance;
        if (Tolerance < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(tolerance), "The tolerance must not be negative.");
        }
    }

    /// <summary>How far the timestamp may be from now, either way.</summary>
    public TimeSpan Tolerance { get; }

    /// <summary>The clock; tests set it.</summary>
    internal Func<DateTimeOffset> Clock { get; set; } = static () => DateTimeOffset.UtcNow;

    /// <summary>The event types this version knows, with their classes.</summary>
    internal static IReadOnlyDictionary<string, Type> KnownEventTypes => EventTypes;

    /// <summary>Verifies a webhook request and returns its event.</summary>
    /// <param name="payload">The raw request body, exactly as received.</param>
    /// <param name="header">Looks up a single-valued request header by name (any case); for ASP.NET Core <c>HttpRequest.Headers</c>, prefer <see cref="VerifyHeaders(byte[], Func{string, IEnumerable{string?}?})"/>.</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent Verify(byte[] payload, Func<string, string?> header)
    {
        if (payload is null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        if (header is null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        var id = NonEmpty(header("webhook-id"));
        var timestamp = NonEmpty(header("webhook-timestamp"));
        var signature = NonEmpty(header("webhook-signature"));
        if (id is null || timestamp is null || signature is null)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.MissingHeaders, "webhook-id, webhook-timestamp and webhook-signature are required.");
        }

        if (id.Any(c => c == ',' || char.IsWhiteSpace(c)))
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidSignature, "webhook-id must not appear more than once.");
        }

        var normalizedSignature = System.Text.RegularExpressions.Regex.Replace(signature, @"([A-Za-z0-9]+,[^\s,]+)\s*,\s*(?=[A-Za-z0-9]+,)", "$1 ");

        if (!timestamp.All(c => c is >= '0' and <= '9') || !long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidTimestamp, "webhook-timestamp is not Unix seconds.");
        }

        var age = Clock().ToUnixTimeSeconds() - seconds;
        var tolerance = (long)Tolerance.TotalSeconds;
        if (age > tolerance)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.TimestampTooOld, $"The webhook is {age} s old; the tolerance is {tolerance} s.");
        }

        if (-age > tolerance)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.TimestampTooNew, $"The webhook is {-age} s in the future; the tolerance is {tolerance} s.");
        }

        var expected = Hmac(_key, id, timestamp, payload);
        var matched = false;
        foreach (var entry in normalizedSignature.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var comma = entry.IndexOf(',');
            if (comma < 0 || entry.Substring(0, comma) != "v1" || comma == entry.Length - 1)
            {
                continue;
            }

            byte[] candidate;
            try
            {
                candidate = Convert.FromBase64String(entry.Substring(comma + 1));
            }
            catch (FormatException)
            {
                continue;
            }

            // Every entry is compared, so the time taken does not depend on which one matches.
            matched |= FixedTimeEquals(candidate, expected);
        }

        if (!matched)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidSignature, "No v1 signature in webhook-signature matches the payload.");
        }

        return Parse(payload);
    }

    /// <summary>Verifies a webhook request using a multi-value header lookup (such as <c>name =&gt; request.Headers[name]</c> in ASP.NET Core), preserving header multiplicity.</summary>
    /// <param name="payload">The raw request body, exactly as received.</param>
    /// <param name="headerValues">Looks up all values for a header name (any case).</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent VerifyHeaders(byte[] payload, Func<string, IEnumerable<string?>?> headerValues)
    {
        if (payload is null)
        {
            throw new ArgumentNullException(nameof(payload));
        }

        if (headerValues is null)
        {
            throw new ArgumentNullException(nameof(headerValues));
        }

        var ids = NonNullList(headerValues("webhook-id"));
        var timestamps = NonNullList(headerValues("webhook-timestamp"));
        var signatures = NonNullList(headerValues("webhook-signature"));
        var joinedSignature = string.Join(" ", signatures).Trim();
        if (ids.Count == 0 || timestamps.Count == 0 || joinedSignature.Length == 0)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.MissingHeaders, "webhook-id, webhook-timestamp and webhook-signature are required.");
        }

        if (ids.Count > 1)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidSignature, "webhook-id must not appear more than once.");
        }

        if (timestamps.Count > 1)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidTimestamp, "webhook-timestamp must not appear more than once.");
        }

        var singleId = ids[0];
        var singleTs = timestamps[0];
        return Verify(payload, name =>
            string.Equals(name, "webhook-id", StringComparison.OrdinalIgnoreCase) ? singleId :
            string.Equals(name, "webhook-timestamp", StringComparison.OrdinalIgnoreCase) ? singleTs :
            string.Equals(name, "webhook-signature", StringComparison.OrdinalIgnoreCase) ? joinedSignature : null);
    }

    /// <summary>Verifies a webhook request using a multi-value header lookup (such as <c>name =&gt; request.Headers[name]</c> in ASP.NET Core), preserving header multiplicity.</summary>
    /// <param name="payload">The raw request body, exactly as received (encoded as UTF-8 to check it).</param>
    /// <param name="headerValues">Looks up all values for a header name (any case).</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent VerifyHeaders(string payload, Func<string, IEnumerable<string?>?> headerValues) =>
        VerifyHeaders(Utf8.GetBytes(payload ?? throw new ArgumentNullException(nameof(payload))), headerValues);

    /// <summary>Verifies a webhook request and returns its event.</summary>
    /// <param name="payload">The raw request body, exactly as received (encoded as UTF-8 to check it).</param>
    /// <param name="header">Looks up a request header by name (any case).</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent Verify(string payload, Func<string, string?> header) =>
        Verify(Utf8.GetBytes(payload ?? throw new ArgumentNullException(nameof(payload))), header);

    /// <summary>Verifies a webhook request and returns its event.</summary>
    /// <param name="payload">The raw request body, exactly as received.</param>
    /// <param name="headers">The request headers (names in any case; a repeated header's values are joined with spaces).</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent Verify(byte[] payload, IEnumerable<KeyValuePair<string, string>> headers) =>
        Verify(payload, Lookup(headers ?? throw new ArgumentNullException(nameof(headers))));

    /// <summary>Verifies a webhook request and returns its event.</summary>
    /// <param name="payload">The raw request body, exactly as received (encoded as UTF-8 to check it).</param>
    /// <param name="headers">The request headers (names in any case; a repeated header's values are joined with spaces).</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify; <see cref="WebhookVerificationException.Reason"/> says why.</exception>
    public WebhookEvent Verify(string payload, IEnumerable<KeyValuePair<string, string>> headers) =>
        Verify(Utf8.GetBytes(payload ?? throw new ArgumentNullException(nameof(payload))), Lookup(headers ?? throw new ArgumentNullException(nameof(headers))));

    /// <summary>The <c>webhook-signature</c> value (<c>v1,&lt;base64&gt;</c>) for a payload: for your tests, or to sign your own events.</summary>
    /// <param name="id">The <c>webhook-id</c>.</param>
    /// <param name="timestamp">The <c>webhook-timestamp</c>.</param>
    /// <param name="payload">The body.</param>
    /// <returns>The signature header value.</returns>
    public string Sign(string id, DateTimeOffset timestamp, string payload) =>
        Sign(id, timestamp, Utf8.GetBytes(payload ?? throw new ArgumentNullException(nameof(payload))));

    /// <summary>The <c>webhook-signature</c> value (<c>v1,&lt;base64&gt;</c>) for a payload: for your tests, or to sign your own events.</summary>
    /// <param name="id">The <c>webhook-id</c>.</param>
    /// <param name="timestamp">The <c>webhook-timestamp</c>.</param>
    /// <param name="payload">The body.</param>
    /// <returns>The signature header value.</returns>
    public string Sign(string id, DateTimeOffset timestamp, byte[] payload)
    {
        if (id is null)
        {
            throw new ArgumentNullException(nameof(id));
        }

        var seconds = timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return "v1," + Convert.ToBase64String(Hmac(_key, id, seconds, payload ?? throw new ArgumentNullException(nameof(payload))));
    }

    private static WebhookEvent Parse(byte[] payload)
    {
        try
        {
            using var document = JsonDocument.Parse(payload);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("type", out var type) || type.ValueKind != JsonValueKind.String)
            {
                throw new WebhookVerificationException(WebhookVerificationReason.InvalidPayload, "The payload is not an event ({ type, created_at, data }).");
            }

            var clrType = EventTypes.TryGetValue(type.GetString()!, out var known) ? known : typeof(UnknownWebhookEvent);
            var result = (WebhookEvent?)root.Deserialize(clrType, IsentJson.Options);
            return result ?? throw new WebhookVerificationException(WebhookVerificationReason.InvalidPayload, "The payload is not an event.");
        }
        catch (JsonException e)
        {
            throw new WebhookVerificationException(WebhookVerificationReason.InvalidPayload, $"The payload is not a valid event: {e.Message}", e);
        }
    }

    private static Func<string, string?> Lookup(IEnumerable<KeyValuePair<string, string>> headers)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in headers)
        {
            if (header.Value is null)
            {
                continue;
            }

            counts[header.Key] = counts.TryGetValue(header.Key, out var c) ? c + 1 : 1;
            map[header.Key] = map.TryGetValue(header.Key, out var existing) ? existing + " " + header.Value : header.Value;
        }

        return name =>
        {
            if (!map.TryGetValue(name, out var value))
            {
                return null;
            }

            if (counts.TryGetValue(name, out var count) && count > 1)
            {
                if (string.Equals(name, "webhook-id", StringComparison.OrdinalIgnoreCase))
                {
                    throw new WebhookVerificationException(WebhookVerificationReason.InvalidSignature, "webhook-id must not appear more than once.");
                }

                if (string.Equals(name, "webhook-timestamp", StringComparison.OrdinalIgnoreCase))
                {
                    throw new WebhookVerificationException(WebhookVerificationReason.InvalidTimestamp, "webhook-timestamp must not appear more than once.");
                }
            }

            return value;
        };
    }

    private static byte[] SecretBytes(string secret)
    {
        if (secret is null)
        {
            throw new ArgumentNullException(nameof(secret));
        }

        var raw = secret.StartsWith(SecretPrefix, StringComparison.Ordinal) ? secret.Substring(SecretPrefix.Length) : secret;
        try
        {
            var bytes = Convert.FromBase64String(raw);
            if (bytes.Length > 0)
            {
                return bytes;
            }
        }
        catch (FormatException)
        {
            // Reported below.
        }

        throw new WebhookVerificationException(WebhookVerificationReason.InvalidSecret, "The signing secret is not a whsec_ secret (base64 after the prefix).");
    }

    private static byte[] Hmac(byte[] key, string id, string timestamp, byte[] payload)
    {
        var prefix = Utf8.GetBytes(id + "." + timestamp + ".");
        var message = new byte[prefix.Length + payload.Length];
        Buffer.BlockCopy(prefix, 0, message, 0, prefix.Length);
        Buffer.BlockCopy(payload, 0, message, prefix.Length, payload.Length);
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(message);
    }

    /// <summary>Compares in time that depends only on the lengths.</summary>
    private static bool FixedTimeEquals(byte[] a, byte[] b)
    {
#if NET5_0_OR_GREATER
        return CryptographicOperations.FixedTimeEquals(a, b);
#else
        if (a.Length != b.Length)
        {
            return false;
        }

        var diff = 0;
        for (var i = 0; i < a.Length; i++)
        {
            diff |= a[i] ^ b[i];
        }

        return diff == 0;
#endif
    }

    private static List<string> NonNullList(IEnumerable<string?>? values)
    {
        var list = new List<string>();
        if (values is null)
        {
            return list;
        }

        foreach (var item in values)
        {
            if (item is not null)
            {
                list.Add(item);
            }
        }

        return list;
    }

    private static string? NonEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;
}
