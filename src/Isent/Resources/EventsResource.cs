using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Automation events: <c>isent.Events</c>.</summary>
public sealed class EventsResource
{
    private readonly IsentHttp _http;

    internal EventsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="SendAsync(SendEventRequest, RequestOptions, CancellationToken)"/>
    public Task<EventAccepted> SendAsync(SendEventRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(request, null, cancellationToken);

    /// <summary>Starts matching automations. A partial 202 sets <c>LimitReached</c>. If all matching runs are blocked the API returns 429 <c>monthly_quota_exceeded</c>. Idempotent: an <c>Idempotency-Key</c> is sent for you and reused by retries. <c>POST /events</c></summary>
    /// <param name="request">The event.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The runs it started.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<EventAccepted> SendAsync(SendEventRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<EventAccepted>("/events", IsentJson.Body(request, nameof(request)), options, cancellationToken, idempotent: true);
}
