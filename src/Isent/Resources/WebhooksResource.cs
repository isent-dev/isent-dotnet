using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Webhook endpoints: <c>isent.Webhooks</c>.</summary>
public sealed class WebhooksResource
{
    private readonly IsentHttp _http;

    internal WebhooksResource(IsentHttp http)
    {
        _http = http;
        Deliveries = new WebhookDeliveriesResource(http);
    }

    /// <summary>The deliveries of an endpoint.</summary>
    public WebhookDeliveriesResource Deliveries { get; }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<Webhook>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>Every endpoint, oldest first. <c>GET /webhooks</c></summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The endpoints.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Webhook>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Webhook>>("/webhooks", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateWebhookRequest, RequestOptions, CancellationToken)"/>
    public Task<WebhookWithSecret> CreateAsync(CreateWebhookRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates an endpoint; the answer carries its signing secret, shown only here. <c>POST /webhooks</c></summary>
    /// <param name="request">The endpoint.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The endpoint with its secret.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<WebhookWithSecret> CreateAsync(CreateWebhookRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<WebhookWithSecret>("/webhooks", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Webhook> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>An endpoint, without its secret. <c>GET /webhooks/{id}</c></summary>
    /// <param name="id">The endpoint's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The endpoint.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Webhook> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Webhook>("/webhooks/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateWebhookRequest, RequestOptions, CancellationToken)"/>
    public Task<Webhook> UpdateAsync(string id, UpdateWebhookRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Changes an endpoint. <c>PATCH /webhooks/{id}</c></summary>
    /// <param name="id">The endpoint's id.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The endpoint.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Webhook> UpdateAsync(string id, UpdateWebhookRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Webhook>("/webhooks/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>Deletes an endpoint. <c>DELETE /webhooks/{id}</c></summary>
    /// <param name="id">The endpoint's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/webhooks/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);

    /// <inheritdoc cref="RotateSecretAsync(string, RequestOptions, CancellationToken)"/>
    public Task<WebhookWithSecret> RotateSecretAsync(string id, CancellationToken cancellationToken = default) =>
        RotateSecretAsync(id, null, cancellationToken);

    /// <summary>Issues a new signing secret; the old one stops working at once. <c>POST /webhooks/{id}/rotate-secret</c></summary>
    /// <param name="id">The endpoint's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The endpoint with its new secret.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<WebhookWithSecret> RotateSecretAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<WebhookWithSecret>("/webhooks/" + PathSegment.Encode(id, nameof(id)) + "/rotate-secret", null, options, cancellationToken);

    /// <inheritdoc cref="TestAsync(string, TestWebhookRequest, RequestOptions, CancellationToken)"/>
    public Task<WebhookDelivery> TestAsync(string id, TestWebhookRequest? request = null, CancellationToken cancellationToken = default) =>
        TestAsync(id, request, null, cancellationToken);

    /// <summary>Sends a signed sample event right away without retries or affecting endpoint failure status. <c>POST /webhooks/{id}/test</c></summary>
    /// <param name="id">The endpoint's id.</param>
    /// <param name="request">The event type to synthesize, or null for the endpoint's first subscribed event.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The delivery.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<WebhookDelivery> TestAsync(string id, TestWebhookRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<WebhookDelivery>("/webhooks/" + PathSegment.Encode(id, nameof(id)) + "/test", IsentJson.Serialize(request ?? new TestWebhookRequest()), options, cancellationToken);

    /// <summary>
    /// Verifies a webhook request and returns its event; the same as <c>new WebhookVerifier(secret).Verify(...)</c>.
    /// Keep a <see cref="WebhookVerifier"/> instead when you verify often.
    /// </summary>
    /// <param name="payload">The raw request body, exactly as received.</param>
    /// <param name="headers">The request headers (names in any case).</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <returns>The event; match on its type.</returns>
    /// <exception cref="WebhookVerificationException">The request did not verify.</exception>
    [SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "Reached through the client, as isent.Webhooks.Verify(...), like the other isent SDKs.")]
    public WebhookEvent Verify(string payload, IEnumerable<KeyValuePair<string, string>> headers, string secret) =>
        new WebhookVerifier(secret).Verify(payload, headers);
}
