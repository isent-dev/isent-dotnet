using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Sending domains: <c>isent.Domains</c>.</summary>
public sealed class DomainsResource
{
    private readonly IsentHttp _http;

    internal DomainsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<Domain>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>Every domain, oldest first, without DNS records. <c>GET /domains</c></summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The domains.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Domain>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Domain>>("/domains", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateDomainRequest, RequestOptions, CancellationToken)"/>
    public Task<Domain> CreateAsync(CreateDomainRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Adds a domain; the answer lists the DNS records to publish. <c>POST /domains</c></summary>
    /// <param name="request">The domain.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The domain.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Domain> CreateAsync(CreateDomainRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Domain>("/domains", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Domain> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>A domain with its DNS records and their status. <c>GET /domains/{id}</c></summary>
    /// <param name="id">The domain's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The domain.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Domain> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Domain>("/domains/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateDomainRequest, RequestOptions, CancellationToken)"/>
    public Task<Domain> UpdateAsync(string id, UpdateDomainRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Changes a domain's settings. <c>PATCH /domains/{id}</c></summary>
    /// <param name="id">The domain's id.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The domain.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Domain> UpdateAsync(string id, UpdateDomainRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Domain>("/domains/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>
    /// Deletes a domain. Its queued and scheduled emails are canceled (status <c>canceled</c>, with the reason in
    /// <c>error</c>). <c>DELETE /domains/{id}</c>
    /// </summary>
    /// <param name="id">The domain's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/domains/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);

    /// <inheritdoc cref="VerifyAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Domain> VerifyAsync(string id, CancellationToken cancellationToken = default) =>
        VerifyAsync(id, null, cancellationToken);

    /// <summary>Checks every DNS record now. <c>POST /domains/{id}/verify</c></summary>
    /// <param name="id">The domain's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The domain.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Domain> VerifyAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Domain>("/domains/" + PathSegment.Encode(id, nameof(id)) + "/verify", null, options, cancellationToken);
}
