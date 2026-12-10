using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Subscription topics: <c>isent.Topics</c>.</summary>
public sealed class TopicsResource
{
    private readonly IsentHttp _http;

    internal TopicsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<Topic>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>Every topic, oldest first. <c>GET /topics</c></summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The topics.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Topic>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Topic>>("/topics", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateTopicRequest, RequestOptions, CancellationToken)"/>
    public Task<Topic> CreateAsync(CreateTopicRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates a topic. <c>POST /topics</c></summary>
    /// <param name="request">The topic.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The topic.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Topic> CreateAsync(CreateTopicRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Topic>("/topics", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Topic> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>A topic. <c>GET /topics/{id}</c></summary>
    /// <param name="id">The topic's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The topic.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Topic> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Topic>("/topics/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateTopicRequest, RequestOptions, CancellationToken)"/>
    public Task<Topic> UpdateAsync(string id, UpdateTopicRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Changes a topic. <c>PATCH /topics/{id}</c></summary>
    /// <param name="id">The topic's id.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The topic.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Topic> UpdateAsync(string id, UpdateTopicRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Topic>("/topics/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>Deletes a topic. <c>DELETE /topics/{id}</c></summary>
    /// <param name="id">The topic's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/topics/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);
}
