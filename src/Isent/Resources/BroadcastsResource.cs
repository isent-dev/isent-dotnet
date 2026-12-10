using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Broadcasts: <c>isent.Broadcasts</c>.</summary>
public sealed class BroadcastsResource
{
    private readonly IsentHttp _http;

    internal BroadcastsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(ListBroadcastsRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<Broadcast>> ListAsync(ListBroadcastsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(request, null, cancellationToken);

    /// <summary>One page of broadcasts, newest first. <c>GET /broadcasts</c></summary>
    /// <param name="request">Page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Broadcast>> ListAsync(ListBroadcastsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Broadcast>>("/broadcasts", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(ListBroadcastsRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<Broadcast> ListAllAsync(ListBroadcastsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(request, null, cancellationToken);

    /// <summary>Every broadcast, fetching pages as you go. <c>GET /broadcasts</c></summary>
    /// <param name="request">Page size, filters and starting cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The items, lazily; a failed page throws <see cref="IsentException"/>.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public IAsyncEnumerable<Broadcast> ListAllAsync(ListBroadcastsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListBroadcastsRequest(), (page, ct) => ListAsync(page, options, ct), item => item.Id, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateBroadcastRequest, RequestOptions, CancellationToken)"/>
    public Task<Broadcast> CreateAsync(CreateBroadcastRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates a draft. <c>POST /broadcasts</c></summary>
    /// <param name="request">The draft.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The broadcast.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Broadcast> CreateAsync(CreateBroadcastRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Broadcast>("/broadcasts", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Broadcast> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>A broadcast. <c>GET /broadcasts/{id}</c></summary>
    /// <param name="id">The broadcast's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The broadcast.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Broadcast> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Broadcast>("/broadcasts/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateBroadcastRequest, RequestOptions, CancellationToken)"/>
    public Task<Broadcast> UpdateAsync(string id, UpdateBroadcastRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Changes a draft. <c>PATCH /broadcasts/{id}</c></summary>
    /// <param name="id">The broadcast's id.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The broadcast.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Broadcast> UpdateAsync(string id, UpdateBroadcastRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Broadcast>("/broadcasts/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="SendAsync(string, SendBroadcastRequest, RequestOptions, CancellationToken)"/>
    public Task<Broadcast> SendAsync(string id, SendBroadcastRequest? request = null, CancellationToken cancellationToken = default) =>
        SendAsync(id, request, null, cancellationToken);

    /// <summary>Sends a draft now, or at <see cref="SendBroadcastRequest.ScheduledAt"/>. <c>POST /broadcasts/{id}/send</c></summary>
    /// <param name="id">The broadcast's id.</param>
    /// <param name="request">When to send, or null to send now.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The broadcast.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Broadcast> SendAsync(string id, SendBroadcastRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Broadcast>("/broadcasts/" + PathSegment.Encode(id, nameof(id)) + "/send", IsentJson.Serialize(request ?? new SendBroadcastRequest()), options, cancellationToken);

    /// <inheritdoc cref="CancelAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Broadcast> CancelAsync(string id, CancellationToken cancellationToken = default) =>
        CancelAsync(id, null, cancellationToken);

    /// <summary>Cancels a scheduled, held or sending broadcast. <c>POST /broadcasts/{id}/cancel</c></summary>
    /// <param name="id">The broadcast's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The broadcast.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Broadcast> CancelAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Broadcast>("/broadcasts/" + PathSegment.Encode(id, nameof(id)) + "/cancel", null, options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>Deletes a draft or canceled broadcast. <c>DELETE /broadcasts/{id}</c></summary>
    /// <param name="id">The broadcast's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/broadcasts/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);
}
