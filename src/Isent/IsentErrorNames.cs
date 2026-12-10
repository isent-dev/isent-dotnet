namespace Isent;

/// <summary>
/// The values of <see cref="IsentException.Name"/>. The API answers with the names of its <c>ApiError</c> enum; the
/// client adds its own for failures without an API answer. Names the API adds later are passed through as they are.
/// </summary>
public static class IsentErrorNames
{
    /// <summary>The request is invalid; the message says what to fix.</summary>
    public const string ValidationError = "validation_error";

    /// <summary>No API key: none was sent, or the client found none (no argument, option or <c>ISENT_API_KEY</c>).</summary>
    public const string MissingApiKey = "missing_api_key";

    /// <summary>The API key is not valid.</summary>
    public const string InvalidApiKey = "invalid_api_key";

    /// <summary>The key may not call this operation (a sending-only key).</summary>
    public const string RestrictedApiKey = "restricted_api_key";

    /// <summary>The team may not do this.</summary>
    public const string Forbidden = "forbidden";

    /// <summary>The resource does not exist.</summary>
    public const string NotFound = "not_found";

    /// <summary>The request conflicts with the resource's state.</summary>
    public const string Conflict = "conflict";

    /// <summary>Too many requests; retried for you when safe.</summary>
    public const string RateLimitExceeded = "rate_limit_exceeded";

    /// <summary>The daily sending quota is used up.</summary>
    public const string DailyQuotaExceeded = "daily_quota_exceeded";

    /// <summary>The monthly sending quota is used up.</summary>
    public const string MonthlyQuotaExceeded = "monthly_quota_exceeded";

    /// <summary>The plan's limit for this resource is reached.</summary>
    public const string PlanLimitReached = "plan_limit_reached";

    /// <summary>Sending is restricted for this team.</summary>
    public const string SendingRestricted = "sending_restricted";

    /// <summary>A new team's daily limit is reached.</summary>
    public const string DailyLimitReached = "daily_limit_reached";

    /// <summary>The account's email address is not verified yet.</summary>
    public const string EmailNotVerified = "email_not_verified";

    /// <summary>Sending is paused for this team.</summary>
    public const string SendingPaused = "sending_paused";

    /// <summary>The from address is not on a verified domain.</summary>
    public const string InvalidFromAddress = "invalid_from_address";

    /// <summary>An attachment is invalid; the client also uses it for an attachment it cannot read or download.</summary>
    public const string InvalidAttachment = "invalid_attachment";

    /// <summary><c>scheduled_at</c> could not be parsed or is out of range.</summary>
    public const string InvalidScheduledAt = "invalid_scheduled_at";

    /// <summary>The <c>Idempotency-Key</c> is not valid.</summary>
    public const string InvalidIdempotencyKey = "invalid_idempotency_key";

    /// <summary>The <c>Idempotency-Key</c> was used before with a different request.</summary>
    public const string InvalidIdempotentRequest = "invalid_idempotent_request";

    /// <summary>A request with the same <c>Idempotency-Key</c> is still in progress.</summary>
    public const string ConcurrentIdempotentRequests = "concurrent_idempotent_requests";

    /// <summary>A signature did not match.</summary>
    public const string InvalidSignature = "invalid_signature";

    /// <summary>The operation is not available.</summary>
    public const string NotImplemented = "not_implemented";

    /// <summary>The API failed; retried for you when safe.</summary>
    public const string InternalServerError = "internal_server_error";

    /// <summary>Client: the request could not be sent, or the connection dropped.</summary>
    public const string NetworkError = "network_error";

    /// <summary>Client: no complete answer within the timeout.</summary>
    public const string Timeout = "timeout";

    /// <summary>
    /// Client: the request was aborted. The .NET client reports cancellation through your
    /// <see cref="System.Threading.CancellationToken"/> as an <see cref="System.OperationCanceledException"/> instead,
    /// as .NET code expects; this name exists for parity with the other isent SDKs.
    /// </summary>
    public const string Aborted = "aborted";

    /// <summary>Client: the API answered with something that is not its usual JSON.</summary>
    public const string UnknownError = "unknown_error";
}
