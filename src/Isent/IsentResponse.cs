using System;
using System.Collections.Generic;
using System.Globalization;

namespace Isent;

/// <summary>
/// What a response said besides its data: the status and headers, with the rate limit and the idempotent-replay flag
/// read for you. Reach it through <see cref="IsentModel.Response"/> on any result.
/// </summary>
public sealed class IsentResponse
{
    /// <summary>Creates the metadata of a response.</summary>
    /// <param name="statusCode">The HTTP status.</param>
    /// <param name="headers">The response headers.</param>
    public IsentResponse(int statusCode, IReadOnlyDictionary<string, string> headers)
    {
        StatusCode = statusCode;
        Headers = headers ?? throw new ArgumentNullException(nameof(headers));
        RateLimit = new RateLimit(IntHeader("ratelimit-limit"), IntHeader("ratelimit-remaining"), IntHeader("ratelimit-reset"));
    }

    /// <summary>The HTTP status.</summary>
    public int StatusCode { get; }

    /// <summary>The response headers with lowercase names (lookups ignore case).</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>The platform request id (<c>x-request-id</c>, else <c>x-vercel-id</c>), for support.</summary>
    public string? RequestId => Header("x-request-id") ?? Header("x-vercel-id");

    /// <summary>
    /// True when this is the stored response of an earlier request with the same <c>Idempotency-Key</c>
    /// (<c>idempotent-replayed: true</c>): nothing was sent again.
    /// </summary>
    public bool IdempotentReplayed => string.Equals(Header("idempotent-replayed"), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>The <c>ratelimit-limit</c>, <c>ratelimit-remaining</c> and <c>ratelimit-reset</c> headers.</summary>
    public RateLimit RateLimit { get; }

    /// <summary>A header's value by name (any case), or null.</summary>
    /// <param name="name">The header name.</param>
    /// <returns>The value; several values are joined with <c>", "</c>.</returns>
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;

    private int? IntHeader(string name) =>
        int.TryParse(Header(name)?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;
}

/// <summary>The rate-limit headers as numbers; null when a header is absent.</summary>
/// <param name="Limit">Requests allowed in the window (<c>ratelimit-limit</c>).</param>
/// <param name="Remaining">Requests left in the window (<c>ratelimit-remaining</c>).</param>
/// <param name="Reset">Seconds until the window resets (<c>ratelimit-reset</c>).</param>
public sealed record RateLimit(int? Limit, int? Remaining, int? Reset);
