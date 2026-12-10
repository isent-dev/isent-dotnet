using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>The deliveries of a webhook endpoint: <c>isent.Webhooks.Deliveries</c>.</summary>
public sealed class WebhookDeliveriesResource
{
    private readonly IsentHttp _http;

    internal WebhookDeliveriesResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(string, ListWebhookDeliveriesRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<WebhookDelivery>> ListAsync(string webhookId, ListWebhookDeliveriesRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(webhookId, request, null, cancellationToken);

    /// <summary>One page of an endpoint's deliveries, newest first. <c>GET /webhooks/{id}/deliveries</c></summary>
    /// <param name="webhookId">The endpoint's id.</param>
    /// <param name="request">Page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<WebhookDelivery>> ListAsync(string webhookId, ListWebhookDeliveriesRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<WebhookDelivery>>("/webhooks/" + PathSegment.Encode(webhookId, nameof(webhookId)) + "/deliveries", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(string, ListWebhookDeliveriesRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<WebhookDelivery> ListAllAsync(string webhookId, ListWebhookDeliveriesRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(webhookId, request, null, cancellationToken);

    /// <summary>Every delivery of an endpoint, fetching pages as you go. <c>GET /webhooks/{id}/deliveries</c></summary>
    /// <param name="webhookId">The endpoint's id.</param>
    /// <param name="request">Page size, filters and starting cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The items, lazily; a failed page throws <see cref="IsentException"/>.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public IAsyncEnumerable<WebhookDelivery> ListAllAsync(string webhookId, ListWebhookDeliveriesRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListWebhookDeliveriesRequest(), (page, ct) => ListAsync(webhookId, page, options, ct), item => item.Id, cancellationToken);

    /// <inheritdoc cref="ReplayAsync(string, string, RequestOptions, CancellationToken)"/>
    public Task<WebhookDelivery> ReplayAsync(string webhookId, string deliveryId, CancellationToken cancellationToken = default) =>
        ReplayAsync(webhookId, deliveryId, null, cancellationToken);

    /// <summary>Sends the same event again (same <c>webhook-id</c>) as a new delivery, tried once right away. <c>POST /webhooks/{id}/deliveries/{deliveryId}/replay</c></summary>
    /// <param name="webhookId">The endpoint's id.</param>
    /// <param name="deliveryId">The delivery's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The new delivery.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<WebhookDelivery> ReplayAsync(string webhookId, string deliveryId, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<WebhookDelivery>("/webhooks/" + PathSegment.Encode(webhookId, nameof(webhookId)) + "/deliveries/" + PathSegment.Encode(deliveryId, nameof(deliveryId)) + "/replay", null, options, cancellationToken);
}
