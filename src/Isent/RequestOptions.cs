using System;
using System.Collections.Generic;

namespace Isent;

/// <summary>Settings for one call, passed before its <see cref="System.Threading.CancellationToken"/>.</summary>
public sealed class RequestOptions
{
    /// <summary>
    /// The <c>Idempotency-Key</c> of <c>emails.send</c>, <c>emails.batch</c> and <c>events.send</c>. The client sends a
    /// UUID v7 for you; pass your own so that a retry from your side (a later process, a queue) returns the first
    /// response instead of sending again. A blank key counts as none. Other operations ignore it.
    /// </summary>
    public string? IdempotencyKey { get; init; }

    /// <summary>How long each attempt of this call may take; overrides <see cref="IsentClientOptions.Timeout"/>.</summary>
    public TimeSpan? Timeout { get; init; }

    private readonly int? _maxRetries;

    /// <summary>
    /// Retries after the first attempt of this call; overrides <see cref="IsentClientOptions.MaxRetries"/>. Only GETs
    /// and the idempotent sends are retried. 0 turns retries off for this call.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public int? MaxRetries
    {
        get => _maxRetries;
        init => _maxRetries = value is < 0
            ? throw new ArgumentOutOfRangeException(nameof(value), value, "MaxRetries must be 0 or more.")
            : value;
    }

    /// <summary>
    /// Extra request headers for this call. An <c>Idempotency-Key</c> here is the call's key on the idempotent sends
    /// (like <see cref="IdempotencyKey"/>) and is sent as given on other operations.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Headers { get; init; }
}
