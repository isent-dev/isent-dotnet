using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>The contacts of a segment: <c>isent.Segments.Contacts</c>.</summary>
public sealed class SegmentContactsResource
{
    private readonly IsentHttp _http;

    internal SegmentContactsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="AddAsync(string, AddSegmentContactsRequest, RequestOptions, CancellationToken)"/>
    public Task<SegmentContactsAdded> AddAsync(string segmentId, AddSegmentContactsRequest request, CancellationToken cancellationToken = default) =>
        AddAsync(segmentId, request, null, cancellationToken);

    /// <summary>Adds contacts by id or email; unknown ones are skipped. <c>POST /segments/{id}/contacts</c></summary>
    /// <param name="segmentId">The segment's id.</param>
    /// <param name="request">The contacts, by id or email.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>How many were added.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<SegmentContactsAdded> AddAsync(string segmentId, AddSegmentContactsRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<SegmentContactsAdded>("/segments/" + PathSegment.Encode(segmentId, nameof(segmentId)) + "/contacts", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="RemoveAsync(string, string, RequestOptions, CancellationToken)"/>
    public Task<SegmentContactRemoved> RemoveAsync(string segmentId, string contactId, CancellationToken cancellationToken = default) =>
        RemoveAsync(segmentId, contactId, null, cancellationToken);

    /// <summary>Removes a contact from a segment. <c>DELETE /segments/{id}/contacts/{contactId}</c></summary>
    /// <param name="segmentId">The segment's id.</param>
    /// <param name="contactId">The contact's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The segment's new count.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<SegmentContactRemoved> RemoveAsync(string segmentId, string contactId, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<SegmentContactRemoved>("/segments/" + PathSegment.Encode(segmentId, nameof(segmentId)) + "/contacts/" + PathSegment.Encode(contactId, nameof(contactId)), options, cancellationToken);
}
