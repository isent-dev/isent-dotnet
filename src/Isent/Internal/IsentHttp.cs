using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.Internal;

/// <summary>One API call: method, path (already encoded), query object and JSON body.</summary>
internal sealed class ApiRequest
{
    internal ApiRequest(HttpMethod method, string path)
    {
        Method = method;
        Path = path;
    }

    internal HttpMethod Method { get; }

    internal string Path { get; }

    /// <summary>An object whose JSON properties become the query string; nulls are left out.</summary>
    internal object? Query { get; init; }

    internal byte[]? Body { get; init; }

    /// <summary>The operation takes an Idempotency-Key: one is generated unless the caller passes one.</summary>
    internal bool Idempotent { get; init; }
}

/// <summary>Sends requests: headers, timeouts, retries with backoff, idempotency keys and error mapping.</summary>
internal sealed class IsentHttp : IDisposable
{
    internal static readonly string UserAgent = "isent-dotnet/" + IsentClient.Version;

    // Backoff: full jitter over 0.5 s, 1 s, 2 s ... capped at 8 s. A retry-after over 60 s is not waited for.
    private const double BackoffBaseMilliseconds = 500;
    private const double BackoffCapMilliseconds = 8_000;
    private static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly string _apiKey;
    private readonly IReadOnlyDictionary<string, string> _defaultHeaders;

    internal IsentHttp(HttpClient http, bool ownsHttp, string apiKey, string baseUrl, TimeSpan timeout, int maxRetries, IReadOnlyDictionary<string, string> defaultHeaders)
    {
        ValidateHeaderValue(apiKey, "Authorization", nameof(apiKey));
        foreach (var pair in defaultHeaders)
        {
            ValidateHeader(pair.Key, pair.Value, nameof(defaultHeaders));
        }

        _http = http;
        _ownsHttp = ownsHttp;
        _apiKey = apiKey;
        BaseUrl = baseUrl;
        Timeout = timeout;
        MaxRetries = maxRetries;
        _defaultHeaders = defaultHeaders;
    }

    internal HttpClient HttpClient => _http;

    internal string BaseUrl { get; }

    internal TimeSpan Timeout { get; }

    internal int MaxRetries { get; }

    /// <summary>Waits between attempts; tests replace it to record the delays.</summary>
    internal Func<TimeSpan, CancellationToken, Task> Delay { get; set; } = Task.Delay;

    /// <summary>A number in [0, 1) for the backoff jitter; tests replace it.</summary>
    internal Func<double> NextRandom { get; set; } = Jitter.Next;

    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }

    internal Task<T> GetAsync<T>(string path, object? query, RequestOptions? options, CancellationToken cancellationToken)
        where T : class =>
        SendAsync<T>(new ApiRequest(HttpMethod.Get, path) { Query = query }, options, cancellationToken);

    internal Task<T> PostAsync<T>(string path, byte[]? body, RequestOptions? options, CancellationToken cancellationToken, bool idempotent = false)
        where T : class =>
        SendAsync<T>(new ApiRequest(HttpMethod.Post, path) { Body = body, Idempotent = idempotent }, options, cancellationToken);

    internal Task<T> PatchAsync<T>(string path, byte[] body, RequestOptions? options, CancellationToken cancellationToken)
        where T : class =>
        SendAsync<T>(new ApiRequest(Patch, path) { Body = body }, options, cancellationToken);

    internal Task<T> DeleteAsync<T>(string path, RequestOptions? options, CancellationToken cancellationToken)
        where T : class =>
        SendAsync<T>(new ApiRequest(HttpMethod.Delete, path), options, cancellationToken);

    private static readonly HttpMethod Patch = new("PATCH");

    internal async Task<T> SendAsync<T>(ApiRequest request, RequestOptions? options, CancellationToken cancellationToken)
        where T : class
    {
        var url = BaseUrl + request.Path + QueryString(request.Query);
        if (options?.IdempotencyKey is not null)
        {
            ValidateHeaderValue(options.IdempotencyKey, "Idempotency-Key", nameof(RequestOptions.IdempotencyKey));
        }

        // A blank key counts as none: one is generated, so a retried send always carries a key.
        var idempotencyKey = request.Idempotent
            ? NonBlank(options?.IdempotencyKey) ?? NonBlank(Find(options?.Headers, "Idempotency-Key")) ?? UuidV7.NewId()
            : null;
        var headers = RequestHeaders<T>(options?.Headers, idempotencyKey, request.Idempotent);
        var retryable = request.Method == HttpMethod.Get || idempotencyKey is not null;
        var timeout = options?.Timeout ?? Timeout;
        var maxRetries = options?.MaxRetries ?? MaxRetries;

        for (var attempt = 0; ; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outcome = await AttemptAsync<T>(request, url, headers, timeout, cancellationToken).ConfigureAwait(false);
            var canRetry = retryable && attempt < maxRetries;
            if (outcome.Error is null)
            {
                return outcome.Value!;
            }

            if (outcome.StatusCode is not { } status)
            {
                if (!(canRetry && outcome.RetryableFailure))
                {
                    throw outcome.Error;
                }

                await Delay(Backoff(attempt), cancellationToken).ConfigureAwait(false);
                continue;
            }

            var transient = status == 429 || (status >= 500 && status != 501);
            if (!(canRetry && transient) || outcome.RetryAfter > MaxRetryAfter)
            {
                throw outcome.Error;
            }

            await Delay(outcome.RetryAfter ?? Backoff(attempt), cancellationToken).ConfigureAwait(false);
        }
    }

    internal TimeSpan Backoff(int attempt)
    {
        var ceiling = Math.Min(BackoffCapMilliseconds, BackoffBaseMilliseconds * Math.Pow(2, attempt));
        return TimeSpan.FromMilliseconds(Math.Floor(NextRandom() * ceiling));
    }

    // The three HTTP-date forms of RFC 9110 section 5.6.7: IMF-fixdate, RFC 850 and asctime. All are GMT.
    private static readonly string[] HttpDateFormats =
    {
        "ddd, dd MMM yyyy HH':'mm':'ss 'GMT'",
        "dddd, dd-MMM-yy HH':'mm':'ss 'GMT'",
        "ddd MMM d HH':'mm':'ss yyyy",
    };

    /// <summary><c>retry-after</c> as a delay, from seconds or an HTTP date; null when absent or unreadable.</summary>
    internal static TimeSpan? ParseRetryAfter(string? value, DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && !double.IsNaN(seconds) && !double.IsInfinity(seconds))
        {
            return TimeSpan.FromSeconds(Math.Max(0, Math.Min(seconds, TimeSpan.MaxValue.TotalSeconds / 2)));
        }

        if (HttpDate(value!, now) is { } date)
        {
            var delay = date - now;
            return delay < TimeSpan.Zero ? TimeSpan.Zero : delay;
        }

        return null;
    }

    /// <summary>
    /// An HTTP date in any of the three forms of RFC 9110, read as GMT in English whatever the current culture; null
    /// otherwise. A two-digit year (RFC 850) is at most 50 years after <paramref name="now"/>, else in the past century.
    /// </summary>
    internal static DateTimeOffset? HttpDate(string value, DateTimeOffset now)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.DateTimeFormat.Calendar.TwoDigitYearMax = now.UtcDateTime.Year + 50;
        return DateTimeOffset.TryParseExact(
            value.Trim(),
            HttpDateFormats,
            culture,
            DateTimeStyles.AllowInnerWhite | DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var date)
            ? date
            : null;
    }

    private Dictionary<string, string> RequestHeaders<T>(IReadOnlyDictionary<string, string>? extra, string? idempotencyKey, bool idempotent)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["Accept"] = typeof(T) == typeof(AttachmentDownload) ? "application/octet-stream" : "application/json",
            ["User-Agent"] = UserAgent,
        };
        foreach (var header in _defaultHeaders)
        {
            ValidateHeader(header.Key, header.Value, "headers");
            // A client-wide Idempotency-Key is never sent: on a send it would turn every later send into a replay of
            // the first, and no other operation takes one. Only emails.send, emails.batch and events.send get a key.
            if (!string.Equals(header.Key, "Idempotency-Key", StringComparison.OrdinalIgnoreCase))
            {
                headers[header.Key] = header.Value;
            }
        }

        if (extra is not null)
        {
            foreach (var header in extra)
            {
                ValidateHeader(header.Key, header.Value, "headers");
                headers[header.Key] = header.Value;
            }
        }

        // The body's type is the client's to set. The key of an idempotent operation is sent exactly once, below.
        headers.Remove("Content-Type");
        if (idempotent)
        {
            headers.Remove("Idempotency-Key");
        }

        headers["Authorization"] = "Bearer " + _apiKey;
        if (idempotencyKey is not null)
        {
            ValidateHeaderValue(idempotencyKey, "Idempotency-Key", nameof(RequestOptions.IdempotencyKey));
            headers["Idempotency-Key"] = idempotencyKey;
        }

        return headers;
    }

    /// <summary>Validates caller-supplied header names (RFC 9110 token) and values (no CR, LF or NUL) before TryAddWithoutValidation.</summary>
    internal static void ValidateHeader(string name, string value, string parameterName)
    {
        if (string.IsNullOrEmpty(name))
        {
            throw new ArgumentException("HTTP header names must not be empty.", parameterName);
        }

        foreach (var ch in name)
        {
            if (!IsTokenChar(ch))
            {
                throw new ArgumentException($"\"{name}\" is not a valid HTTP header name.", parameterName);
            }
        }

        ValidateHeaderValue(value, name, parameterName);
    }

    internal static void ValidateHeaderValue(string value, string headerName, string parameterName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(parameterName, $"The value of HTTP header \"{headerName}\" must not be null.");
        }

        foreach (var ch in value)
        {
            if (ch is '\r' or '\n' or '\0')
            {
                throw new ArgumentException($"The value of HTTP header \"{headerName}\" must not contain CR, LF or NUL characters.", parameterName);
            }
        }
    }

    private static bool IsTokenChar(char ch) =>
        (ch >= '0' && ch <= '9')
        || (ch >= 'A' && ch <= 'Z')
        || (ch >= 'a' && ch <= 'z')
        || ch is '!' or '#' or '$' or '%' or '&' or '\'' or '*' or '+' or '-' or '.' or '^' or '_' or '`' or '|' or '~';

    private async Task<Attempt<T>> AttemptAsync<T>(ApiRequest request, string url, Dictionary<string, string> headers, TimeSpan timeout, CancellationToken cancellationToken)
        where T : class
    {
        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout != System.Threading.Timeout.InfiniteTimeSpan)
        {
            timeoutSource.CancelAfter(timeout);
        }

        int status;
        string reason;
        byte[] body;
        IReadOnlyDictionary<string, string> responseHeaders;
        try
        {
            using var message = new HttpRequestMessage(request.Method, url);
            foreach (var header in headers)
            {
                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            if (request.Body is not null)
            {
                message.Content = new ByteArrayContent(request.Body);
                message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            var sent = message.RequestUri;
            using var response = await _http.SendAsync(message, HttpCompletionOption.ResponseContentRead, timeoutSource.Token).ConfigureAwait(false);

            // The client never follows a redirect. An HttpClient of your own whose handler does (AllowAutoRedirect, the
            // default of HttpClientHandler) has already been sent elsewhere: its answer is not the API's.
            if (response.RequestMessage?.RequestUri is { } reached && reached != sent)
            {
                var reachedOrigin = reached.IsAbsoluteUri && (reached.Scheme == Uri.UriSchemeHttp || reached.Scheme == Uri.UriSchemeHttps)
                    ? reached.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped)
                    : "<redirected-url>";
                return Attempt<T>.Failure(
                    new IsentException(
                        IsentErrorNames.UnknownError,
                        $"The API redirected the request to {reachedOrigin}, and the HttpClient followed. "
                        + "The client never follows redirects: give its HttpClient a handler with AllowAutoRedirect = false."),
                    retryable: false);
            }

            status = (int)response.StatusCode;
            reason = response.ReasonPhrase ?? "";
            responseHeaders = HeadersOf(response);
#if NET5_0_OR_GREATER
            body = await response.Content.ReadAsByteArrayAsync(timeoutSource.Token).ConfigureAwait(false);
#else
            body = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
#endif
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException e)
        {
            // Our timeout, or HttpClient.Timeout when the caller's HttpClient has a shorter one.
            return Attempt<T>.Failure(new IsentException(IsentErrorNames.Timeout, $"No answer within {Describe(timeout)}.", innerException: e), retryable: true);
        }
        catch (Exception e) when (e is HttpRequestException or IOException)
        {
            return Attempt<T>.Failure(new IsentException(IsentErrorNames.NetworkError, $"The request failed: {e.Message}", innerException: e), retryable: true);
        }

        var requestId = RequestId(responseHeaders);
        var retryAfter = ParseRetryAfter(Find(responseHeaders, "retry-after"), DateTimeOffset.UtcNow);
        if (status < 200 || status > 299)
        {
            return Attempt<T>.Response(status, retryAfter, ApiError(status, reason, body, responseHeaders, requestId));
        }

        T? value;
        try
        {
            // Even an empty file or a body that looks like JSON is an attachment on a successful download.
            value = typeof(T) == typeof(AttachmentDownload)
                ? new AttachmentDownload(body) as T
                : IsBlank(body) ? null : JsonSerializer.Deserialize<T>(body, IsentJson.Options);
        }
        catch (JsonException e)
        {
            return Attempt<T>.Response(status, retryAfter, new IsentException(
                IsentErrorNames.UnknownError, "The API answered with a body that is not the expected JSON.", status, requestId, responseHeaders, e));
        }

        if (value is null)
        {
            return Attempt<T>.Response(status, retryAfter, new IsentException(
                IsentErrorNames.UnknownError, "The API answered without a body.", status, requestId, responseHeaders));
        }

        if (value is IsentModel model)
        {
            model.Response = new IsentResponse(status, responseHeaders);
        }

        return Attempt<T>.Success(value);
    }

    private static IsentException ApiError(int status, string reason, byte[] body, IReadOnlyDictionary<string, string> headers, string? requestId)
    {
        if (!IsBlank(body))
        {
            try
            {
                using var document = JsonDocument.Parse(body);
                var root = document.RootElement;
                if (root.ValueKind == JsonValueKind.Object
                    && root.TryGetProperty("name", out var name) && name.ValueKind == JsonValueKind.String
                    && root.TryGetProperty("message", out var message) && message.ValueKind == JsonValueKind.String)
                {
                    // StatusCode is the HTTP status: the body's copy of it is not trusted (mocks and proxies get it wrong).
                    return new IsentException(name.GetString()!, message.GetString()!, status, requestId, headers);
                }
            }
            catch (JsonException)
            {
                // Reported below.
            }
        }

        var statusText = reason.Length == 0 ? status.ToString(CultureInfo.InvariantCulture) : $"{status} {reason}";
        return new IsentException(IsentErrorNames.UnknownError, $"The API answered {statusText} without an error body.", status, requestId, headers);
    }

    internal static string? RequestId(IReadOnlyDictionary<string, string> headers) =>
        Find(headers, "x-request-id") ?? Find(headers, "x-vercel-id");

    private static Dictionary<string, string> HeadersOf(HttpResponseMessage response)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in response.Headers)
        {
            headers[Lower(header.Key)] = string.Join(", ", header.Value);
        }

        foreach (var header in response.Content.Headers)
        {
            headers[Lower(header.Key)] = string.Join(", ", header.Value);
        }

        return headers;
    }

    private static string QueryString(object? query)
    {
        if (query is null)
        {
            return "";
        }

        var element = JsonSerializer.SerializeToElement(query, query.GetType(), IsentJson.Options);
        var builder = new StringBuilder();
        foreach (var property in element.EnumerateObject())
        {
            var value = property.Value.ValueKind switch
            {
                JsonValueKind.Null or JsonValueKind.Undefined => null,
                JsonValueKind.String => property.Value.GetString(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => property.Value.GetRawText(),
            };
            if (value is null)
            {
                continue;
            }

            builder.Append(builder.Length == 0 ? '?' : '&')
                .Append(Uri.EscapeDataString(property.Name))
                .Append('=')
                .Append(Uri.EscapeDataString(value));
        }

        return builder.ToString();
    }

    internal static string? Find(IReadOnlyDictionary<string, string>? headers, string name)
    {
        if (headers is null)
        {
            return null;
        }

        if (headers.TryGetValue(name, out var direct))
        {
            return direct;
        }

        foreach (var header in headers)
        {
            if (string.Equals(header.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                return header.Value;
            }
        }

        return null;
    }

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static bool IsBlank(byte[] body)
    {
        foreach (var b in body)
        {
            if (b is not ((byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n'))
            {
                return false;
            }
        }

        return true;
    }

#pragma warning disable CA1308 // Header names are lowercased by convention (HTTP/2 sends them so).
    private static string Lower(string name) => name.ToLowerInvariant();
#pragma warning restore CA1308

    internal static string Describe(TimeSpan timeout) =>
        timeout.TotalSeconds >= 1 && timeout.TotalSeconds % 1 == 0
            ? $"{timeout.TotalSeconds.ToString(CultureInfo.InvariantCulture)} s"
            : $"{timeout.TotalMilliseconds.ToString(CultureInfo.InvariantCulture)} ms";

    private readonly struct Attempt<T>
        where T : class
    {
        private Attempt(T? value, IsentException? error, int? statusCode, TimeSpan? retryAfter, bool retryableFailure)
        {
            Value = value;
            Error = error;
            StatusCode = statusCode;
            RetryAfter = retryAfter;
            RetryableFailure = retryableFailure;
        }

        internal T? Value { get; }

        internal IsentException? Error { get; }

        /// <summary>The HTTP status; null when no response arrived.</summary>
        internal int? StatusCode { get; }

        internal TimeSpan? RetryAfter { get; }

        internal bool RetryableFailure { get; }

        internal static Attempt<T> Success(T value) => new(value, null, null, null, false);

        internal static Attempt<T> Response(int status, TimeSpan? retryAfter, IsentException error) => new(null, error, status, retryAfter, false);

        internal static Attempt<T> Failure(IsentException error, bool retryable) => new(null, error, null, null, retryable);
    }
}

/// <summary>Thread-safe jitter for backoff (not security sensitive).</summary>
internal static class Jitter
{
    [ThreadStatic]
    private static Random? _random;

#pragma warning disable CA5394 // Backoff jitter needs no cryptographic randomness.
    internal static double Next() => (_random ??= new Random(Guid.NewGuid().GetHashCode())).NextDouble();
#pragma warning restore CA5394
}

/// <summary>Path segments: percent-encoded, with <c>@</c> and <c>+</c> kept readable (contacts and suppressions by address).</summary>
internal static class PathSegment
{
    internal static string Encode(string value, string parameterName)
    {
        if (value is null)
        {
            throw new ArgumentNullException(parameterName);
        }

        if (value.Trim().Length == 0)
        {
            throw new ArgumentException("The value must not be empty.", parameterName);
        }

        // A URL resolver turns these into another endpoint.
        if (value is "." or "..")
        {
            throw new ArgumentException($"\"{value}\" is not a valid id.", parameterName);
        }

        return Uri.EscapeDataString(value).Replace("%40", "@").Replace("%2B", "+");
    }
}
