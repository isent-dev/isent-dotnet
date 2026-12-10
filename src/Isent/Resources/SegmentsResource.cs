using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Segments of contacts: <c>isent.Segments</c>.</summary>
public sealed class SegmentsResource
{
    private readonly IsentHttp _http;

    internal SegmentsResource(IsentHttp http)
    {
        _http = http;
        Contacts = new SegmentContactsResource(http);
    }

    /// <summary>The contacts of a segment.</summary>
    public SegmentContactsResource Contacts { get; }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<Segment>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>Every segment, oldest first. <c>GET /segments</c></summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The segments.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Segment>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Segment>>("/segments", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateSegmentRequest, RequestOptions, CancellationToken)"/>
    public Task<Segment> CreateAsync(CreateSegmentRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates a segment. <c>POST /segments</c></summary>
    /// <param name="request">The segment.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The segment.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Segment> CreateAsync(CreateSegmentRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Segment>("/segments", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Segment> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>A segment. <c>GET /segments/{id}</c></summary>
    /// <param name="id">The segment's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The segment.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Segment> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Segment>("/segments/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateSegmentRequest, RequestOptions, CancellationToken)"/>
    public Task<Segment> UpdateAsync(string id, UpdateSegmentRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Changes a segment. <c>PATCH /segments/{id}</c></summary>
    /// <param name="id">The segment's id.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The segment.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Segment> UpdateAsync(string id, UpdateSegmentRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Segment>("/segments/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>Deletes a segment; its contacts stay. <c>DELETE /segments/{id}</c></summary>
    /// <param name="id">The segment's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/segments/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);
}
