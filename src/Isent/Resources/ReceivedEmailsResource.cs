using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Received messages and their attachments, under <c>isent.ReceivedEmails</c>.</summary>
public sealed class ReceivedEmailsResource
{
    private readonly IsentHttp _http;

    internal ReceivedEmailsResource(IsentHttp http)
    {
        _http = http;
        Attachments = new ReceivedEmailAttachmentsResource(http);
    }

    /// <summary>Download a received message's attachments.</summary>
    public ReceivedEmailAttachmentsResource Attachments { get; }

    /// <inheritdoc cref="ListAsync(ListReceivedEmailsRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<ReceivedEmail>> ListAsync(ListReceivedEmailsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(request, null, cancellationToken);

    /// <summary>One page of received emails, newest first. <c>GET /received-emails</c></summary>
    /// <param name="request">Filters, page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<ReceivedEmail>> ListAsync(ListReceivedEmailsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<ReceivedEmail>>("/received-emails", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(ListReceivedEmailsRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<ReceivedEmail> ListAllAsync(ListReceivedEmailsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(request, null, cancellationToken);

    /// <summary>All matching received emails, fetching pages as you go. <c>GET /received-emails</c></summary>
    /// <param name="request">Filters, page size and starting cursor, or null.</param>
    /// <param name="options">Settings for each page's call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The messages, lazily.</returns>
    /// <exception cref="IsentException">A page failed.</exception>
    public IAsyncEnumerable<ReceivedEmail> ListAllAsync(ListReceivedEmailsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListReceivedEmailsRequest(), (page, ct) => ListAsync(page, options, ct), email => email.Id, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<ReceivedEmailDetail> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>A received email with its parsed body and attachments. <c>GET /received-emails/{id}</c></summary>
    /// <param name="id">The received email's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The received message.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<ReceivedEmailDetail> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<ReceivedEmailDetail>("/received-emails/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);
}
