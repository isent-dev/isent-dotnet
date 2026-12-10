using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Contacts: <c>isent.Contacts</c>.</summary>
public sealed class ContactsResource
{
    private readonly IsentHttp _http;

    internal ContactsResource(IsentHttp http)
    {
        _http = http;
        Topics = new ContactTopicsResource(http);
    }

    /// <summary>A contact's topic subscriptions.</summary>
    public ContactTopicsResource Topics { get; }

    /// <inheritdoc cref="ListAsync(ListContactsRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<Contact>> ListAsync(ListContactsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(request, null, cancellationToken);

    /// <summary>One page of contacts, newest first. <c>GET /contacts</c></summary>
    /// <param name="request">Filters, page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Contact>> ListAsync(ListContactsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Contact>>("/contacts", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(ListContactsRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<Contact> ListAllAsync(ListContactsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(request, null, cancellationToken);

    /// <summary>Every matching contact, fetching pages as you go. <c>GET /contacts</c></summary>
    /// <param name="request">Page size, filters and starting cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The items, lazily; a failed page throws <see cref="IsentException"/>.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public IAsyncEnumerable<Contact> ListAllAsync(ListContactsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListContactsRequest(), (page, ct) => ListAsync(page, options, ct), item => item.Id, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateContactRequest, RequestOptions, CancellationToken)"/>
    public Task<Contact> CreateAsync(CreateContactRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates a contact. <c>POST /contacts</c></summary>
    /// <param name="request">The contact.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The contact.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Contact> CreateAsync(CreateContactRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Contact>("/contacts", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Contact> GetAsync(string idOrEmail, CancellationToken cancellationToken = default) =>
        GetAsync(idOrEmail, null, cancellationToken);

    /// <summary>A contact, by id or email address. <c>GET /contacts/{id}</c></summary>
    /// <param name="idOrEmail">The contact's id or email address.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The contact.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Contact> GetAsync(string idOrEmail, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Contact>("/contacts/" + PathSegment.Encode(idOrEmail, nameof(idOrEmail)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateContactRequest, RequestOptions, CancellationToken)"/>
    public Task<Contact> UpdateAsync(string idOrEmail, UpdateContactRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(idOrEmail, request, null, cancellationToken);

    /// <summary>Changes a contact. <c>PATCH /contacts/{id}</c></summary>
    /// <param name="idOrEmail">The contact's id or email address.</param>
    /// <param name="request">The changes; properties are merged.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The contact.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Contact> UpdateAsync(string idOrEmail, UpdateContactRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Contact>("/contacts/" + PathSegment.Encode(idOrEmail, nameof(idOrEmail)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string idOrEmail, CancellationToken cancellationToken = default) =>
        DeleteAsync(idOrEmail, null, cancellationToken);

    /// <summary>Deletes a contact. <c>DELETE /contacts/{id}</c></summary>
    /// <param name="idOrEmail">The contact's id or email address.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string idOrEmail, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/contacts/" + PathSegment.Encode(idOrEmail, nameof(idOrEmail)), options, cancellationToken);
}
