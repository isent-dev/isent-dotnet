using System;
using System.Collections.Generic;

namespace Isent;

/// <summary>
/// Settings for an <see cref="IsentClient"/>. Every property has a default, so <c>new IsentClientOptions()</c> works
/// when the <c>ISENT_API_KEY</c> environment variable is set. Bound from the <c>"Isent"</c> configuration section by
/// <c>services.AddIsent()</c> in the Isent.Extensions.DependencyInjection package.
/// </summary>
public sealed class IsentClientOptions
{
    /// <summary>The production API: <c>https://api.isent.dev/v1</c>.</summary>
    public const string DefaultBaseUrl = "https://api.isent.dev/v1";

    /// <summary>The default time each attempt may take: 30 seconds.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The default number of retries after the first attempt: 2.</summary>
    public const int DefaultMaxRetries = 2;

    /// <summary>
    /// An <c>is_live_</c> or <c>is_test_</c> API key. When null or blank, the <c>ISENT_API_KEY</c> environment variable
    /// is used; the client throws an <see cref="IsentException"/> named <c>missing_api_key</c> when neither is set.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// The API's base URL. Default: the <c>ISENT_BASE_URL</c> environment variable, else
    /// <see cref="DefaultBaseUrl"/>.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// How long one attempt may take, response body included; retries get a fresh timeout. Default 30 seconds.
    /// <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> turns it off.
    /// </summary>
    public TimeSpan Timeout { get; set; } = DefaultTimeout;

    /// <summary>
    /// Retries after the first attempt, for requests that are safe to repeat: GETs, and POSTs that carry an
    /// <c>Idempotency-Key</c>. Default 2; 0 turns retries off.
    /// </summary>
    public int MaxRetries { get; set; } = DefaultMaxRetries;

    /// <summary>
    /// Headers sent with every request. <c>Authorization</c> is always the client's own, and an
    /// <c>Idempotency-Key</c> here is ignored by <c>emails.send</c>, <c>emails.batch</c> and <c>events.send</c>: one
    /// fixed key would make every later send a replay of the first. Pass a key per call with
    /// <see cref="RequestOptions.IdempotencyKey"/> (or a per-call header) instead. Other operations send it as given.
    /// </summary>
    public IDictionary<string, string> DefaultHeaders { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}
