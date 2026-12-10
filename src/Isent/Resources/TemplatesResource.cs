using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Email templates: <c>isent.Templates</c>.</summary>
public sealed class TemplatesResource
{
    private readonly IsentHttp _http;

    internal TemplatesResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="ListAsync(RequestOptions, CancellationToken)"/>
    public Task<IsentList<Template>> ListAsync(CancellationToken cancellationToken = default) =>
        ListAsync(null, cancellationToken);

    /// <summary>Every template, last updated first. <c>GET /templates</c></summary>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The templates.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Template>> ListAsync(RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Template>>("/templates", null, options, cancellationToken);

    /// <inheritdoc cref="CreateAsync(CreateTemplateRequest, RequestOptions, CancellationToken)"/>
    public Task<Template> CreateAsync(CreateTemplateRequest request, CancellationToken cancellationToken = default) =>
        CreateAsync(request, null, cancellationToken);

    /// <summary>Creates a draft; publish it to use it. <c>POST /templates</c></summary>
    /// <param name="request">The draft.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The template.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Template> CreateAsync(CreateTemplateRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Template>("/templates", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Template> GetAsync(string idOrAlias, CancellationToken cancellationToken = default) =>
        GetAsync(idOrAlias, null, cancellationToken);

    /// <summary>A template, by id or alias. <c>GET /templates/{id}</c></summary>
    /// <param name="idOrAlias">The template's id or alias.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The template.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Template> GetAsync(string idOrAlias, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<Template>("/templates/" + PathSegment.Encode(idOrAlias, nameof(idOrAlias)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateTemplateRequest, RequestOptions, CancellationToken)"/>
    public Task<Template> UpdateAsync(string idOrAlias, UpdateTemplateRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(idOrAlias, request, null, cancellationToken);

    /// <summary>
    /// Changes the draft; the published version stays until you publish. Setting html makes the template an html
    /// template (editor <c>html</c>). <c>PATCH /templates/{id}</c>
    /// </summary>
    /// <param name="idOrAlias">The template's id or alias.</param>
    /// <param name="request">The changes.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The template.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Template> UpdateAsync(string idOrAlias, UpdateTemplateRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Template>("/templates/" + PathSegment.Encode(idOrAlias, nameof(idOrAlias)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="PublishAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Template> PublishAsync(string idOrAlias, CancellationToken cancellationToken = default) =>
        PublishAsync(idOrAlias, null, cancellationToken);

    /// <summary>Snapshots the draft as the new version that sends use. <c>POST /templates/{id}/publish</c></summary>
    /// <param name="idOrAlias">The template's id or alias.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The template.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Template> PublishAsync(string idOrAlias, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Template>("/templates/" + PathSegment.Encode(idOrAlias, nameof(idOrAlias)) + "/publish", null, options, cancellationToken);

    /// <inheritdoc cref="DeleteAsync(string, RequestOptions, CancellationToken)"/>
    public Task<DeletedObject> DeleteAsync(string idOrAlias, CancellationToken cancellationToken = default) =>
        DeleteAsync(idOrAlias, null, cancellationToken);

    /// <summary>Deletes a template. <c>DELETE /templates/{id}</c></summary>
    /// <param name="idOrAlias">The template's id or alias.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>What was deleted.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<DeletedObject> DeleteAsync(string idOrAlias, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.DeleteAsync<DeletedObject>("/templates/" + PathSegment.Encode(idOrAlias, nameof(idOrAlias)), options, cancellationToken);
}
