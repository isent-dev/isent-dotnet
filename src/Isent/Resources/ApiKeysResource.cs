using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>API keys: <c>isent.ApiKeys</c>.</summary>
public sealed class ApiKeysResource
{
    private readonly IsentHttp _http;

    internal ApiKeysResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<ApiKey>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>
    /// Every key that works now, newest first (revoked and expired keys are left out); tokens are never returned again.
    /// <c>GET /api-keys</c>
    /// </summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The keys.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<ApiKey>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<ApiKey>>("/api-keys", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateApiKeyRequest, RequestOptions, CancellationToken)"/>
    public Task<ApiKeyCreated> CreateAsync(CreateApiKeyRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>
    /// Creates a key. Its token is in this answer only: store it now. A key created with an API key is tied to it:
    /// revoking that key revokes this one too, and it expires when that key does (<see cref="ApiKey.ExpiresAt"/>). To
    /// rotate a key, create the replacement in the dashboard or with a key you keep. A team can hold 50 active keys;
    /// past that, this fails with 422 until a key is revoked. <c>POST /api-keys</c>
    /// </summary>
    /// <param name="request">The key.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The key with its token.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<ApiKeyCreated> CreateAsync(CreateApiKeyRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<ApiKeyCreated>("/api-keys", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string id, CancellationToken cancellationToken = default) =>
        DeleteAsync(id, null, cancellationToken);

    /// <summary>
    /// Revokes a key: requests with it fail from now on. Keys created with it (their <see cref="ApiKey.ParentKeyId"/>)
    /// are revoked too, and the keys they created. <c>DELETE /api-keys/{id}</c>
    /// </summary>
    /// <param name="id">The key's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/api-keys/" + PathSegment.Encode(id, nameof(id)), options, cancellationToken);
}
