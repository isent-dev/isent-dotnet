using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Suppressed addresses: <c>isent.Suppressions</c>.</summary>
public sealed class SuppressionsResource
{
    private readonly IsentHttp _http;

    internal SuppressionsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(ListSuppressionsRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<Suppression>> ListAsync(ListSuppressionsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(request, null, cancellationToken);

    /// <summary>One page of suppressed addresses, newest first. <c>GET /suppressions</c></summary>
    /// <param name="request">Filters, page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Suppression>> ListAsync(ListSuppressionsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Suppression>>("/suppressions", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(ListSuppressionsRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<Suppression> ListAllAsync(ListSuppressionsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(request, null, cancellationToken);

    /// <summary>Every matching suppression, fetching pages as you go. <c>GET /suppressions</c></summary>
    /// <param name="request">Page size, filters and starting cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The items, lazily; a failed page throws <see cref="IsentException"/>.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public IAsyncEnumerable<Suppression> ListAllAsync(ListSuppressionsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListSuppressionsRequest(), (page, ct) => ListAsync(page, options, ct), item => item.Id, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateSuppressionRequest, RequestOptions, CancellationToken)"/>
    public Task<Suppression> CreateAsync(CreateSuppressionRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Suppresses an address: 201 when new, 200 with the existing entry when already listed. <c>POST /suppressions</c></summary>
    /// <param name="request">The address.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The suppression.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Suppression> CreateAsync(CreateSuppressionRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Suppression>("/suppressions", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedSuppression> DeleteAsync(string emailOrId, CancellationToken cancellationToken = default) =>
        DeleteAsync(emailOrId, null, cancellationToken);

    /// <summary>
    /// Removes a suppression; isent can send to the address again. Complaint suppressions cannot be removed (409
    /// <c>conflict</c>). <c>DELETE /suppressions/{email}</c>
    /// </summary>
    /// <param name="emailOrId">The address or the suppression's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedSuppression> DeleteAsync(string emailOrId, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedSuppression>("/suppressions/" + PathSegment.Encode(emailOrId, nameof(emailOrId)), options, cancellationToken);
}
