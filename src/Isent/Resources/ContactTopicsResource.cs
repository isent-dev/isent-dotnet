using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>A contact's topic subscriptions: <c>isent.Contacts.Topics</c>.</summary>
public sealed class ContactTopicsResource
{
    private readonly IsentHttp _http;

    internal ContactTopicsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(string, RequestOptions, CancellationToken)"/>
    public Task<IsentList<ContactTopic>> ListAsync(string idOrEmail, CancellationToken cancellationToken = default) =>
        ListAsync(idOrEmail, null, cancellationToken);

    /// <summary>The contact's subscription to every topic. <c>GET /contacts/{id}/topics</c></summary>
    /// <param name="idOrEmail">The contact's id or email address.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The subscriptions.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<ContactTopic>> ListAsync(string idOrEmail, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<ContactTopic>>("/contacts/" + PathSegment.Encode(idOrEmail, nameof(idOrEmail)) + "/topics", null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, IEnumerable{TopicSubscription}, RequestOptions, CancellationToken)"/>
    public Task<IsentList<ContactTopic>> UpdateAsync(string idOrEmail, IEnumerable<TopicSubscription> topics, CancellationToken cancellationToken = default) =>
        UpdateAsync(idOrEmail, topics, null, cancellationToken);

    /// <summary>Subscribes or unsubscribes; answers the subscriptions after the change. <c>PATCH /contacts/{id}/topics</c></summary>
    /// <param name="idOrEmail">The contact's id or email address.</param>
    /// <param name="topics">The subscriptions to set.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The subscriptions.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<ContactTopic>> UpdateAsync(string idOrEmail, IEnumerable<TopicSubscription> topics, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<IsentList<ContactTopic>>("/contacts/" + PathSegment.Encode(idOrEmail, nameof(idOrEmail)) + "/topics", IsentJson.Body(topics, nameof(topics)), options, cancellationToken);
}
