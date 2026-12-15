using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Send and manage emails: <c>isent.Emails</c>.</summary>
public sealed class EmailsResource
{
    private readonly IsentHttp _http;

    internal EmailsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="SendAsync(SendEmailRequest, RequestOptions, CancellationToken)"/>
    public Task<SendEmailResponse> SendAsync(SendEmailRequest request, CancellationToken cancellationToken = default) =>
        SendAsync(request, null, cancellationToken);

    /// <summary>
    /// Sends one email now, or at <see cref="SendEmailRequest.ScheduledAt"/>. Idempotent: an <c>Idempotency-Key</c> is
    /// sent for you (pass your own in <see cref="RequestOptions.IdempotencyKey"/>) and reused by retries. Attachments
    /// are read or downloaded first, within the call's timeout and cancellation. <c>POST /emails</c>
    /// </summary>
    /// <param name="request">The email.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call, its downloads and its retries.</param>
    /// <returns>The email's id; <see cref="IsentModel.Response"/> tells a replay (<see cref="IsentResponse.IdempotentReplayed"/>).</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public async Task<SendEmailResponse> SendAsync(SendEmailRequest request, RequestOptions? options, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        var resolved = await ResolveAttachmentsAsync(request, options, cancellationToken).ConfigureAwait(false);
        return await _http.PostAsync<SendEmailResponse>("/emails", IsentJson.Serialize(resolved), options, cancellationToken, idempotent: true).ConfigureAwait(false);
    }

    /// <inheritdoc cref="SimulateAsync(SimulateEmailRequest, RequestOptions, CancellationToken)"/>
    public Task<SandboxEmail> SimulateAsync(SimulateEmailRequest request, CancellationToken cancellationToken = default) =>
        SimulateAsync(request, null, cancellationToken);

    /// <summary>Preview a message and simulate an event without delivery. <c>POST /sandbox/emails</c></summary>
    /// <param name="request">The message and event to simulate.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The rendered preview and sample event.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<SandboxEmail> SimulateAsync(SimulateEmailRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<SandboxEmail>("/sandbox/emails", IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="BatchAsync(IEnumerable{BatchEmailRequest}, RequestOptions, CancellationToken)"/>
    public Task<SendBatchResponse> BatchAsync(IEnumerable<BatchEmailRequest> emails, CancellationToken cancellationToken = default) =>
        BatchAsync(emails, null, cancellationToken);

    /// <summary>
    /// Sends 1 to 100 emails in one request, validated together: if one is invalid, none is sent. No attachments or
    /// scheduling: <see cref="BatchEmailRequest"/> has neither. Idempotent, like <c>SendAsync</c>.
    /// <c>POST /emails/batch</c>
    /// </summary>
    /// <param name="emails">The emails.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>One id per email, in order.</returns>
    /// <exception cref="ArgumentException">An email is null.</exception>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<SendBatchResponse> BatchAsync(IEnumerable<BatchEmailRequest> emails, RequestOptions? options, CancellationToken cancellationToken = default)
    {
        if (emails is null)
        {
            throw new ArgumentNullException(nameof(emails));
        }

        var list = emails.ToList();
        if (list.Any(email => email is null))
        {
            throw new ArgumentException("The emails must not contain null.", nameof(emails));
        }

        return _http.PostAsync<SendBatchResponse>("/emails/batch", IsentJson.Serialize(list), options, cancellationToken, idempotent: true);
    }

    /// <inheritdoc cref="ListAsync(ListEmailsRequest, RequestOptions, CancellationToken)"/>
    public Task<IsentList<Email>> ListAsync(ListEmailsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAsync(request, null, cancellationToken);

    /// <summary>One page of sent emails, newest first, without their content. <c>GET /emails</c></summary>
    /// <param name="request">Page size and cursor, or null.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The page.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<IsentList<Email>> ListAsync(ListEmailsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<IsentList<Email>>("/emails", request, options, cancellationToken);

    /// <inheritdoc cref="ListAllAsync(ListEmailsRequest, RequestOptions, CancellationToken)"/>
    public IAsyncEnumerable<Email> ListAllAsync(ListEmailsRequest? request = null, CancellationToken cancellationToken = default) =>
        ListAllAsync(request, null, cancellationToken);

    /// <summary>Every sent email from <c>request.After</c> on, fetching pages as you go. <c>GET /emails</c></summary>
    /// <param name="request">Page size and starting cursor, or null.</param>
    /// <param name="options">Settings for each page's call, or null.</param>
    /// <param name="cancellationToken">Cancels the walk.</param>
    /// <returns>The emails, lazily.</returns>
    /// <exception cref="IsentException">A page failed.</exception>
    public IAsyncEnumerable<Email> ListAllAsync(ListEmailsRequest? request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        Paginator.PaginateAsync(request ?? new ListEmailsRequest(), (page, ct) => ListAsync(page, options, ct), email => email.Id, cancellationToken);

    /// <inheritdoc cref="GetAsync(string, RequestOptions, CancellationToken)"/>
    public Task<EmailDetail> GetAsync(string id, CancellationToken cancellationToken = default) =>
        GetAsync(id, null, cancellationToken);

    /// <summary>An email with its content and delivery events. <c>GET /emails/{id}</c></summary>
    /// <param name="id">The email's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The email.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<EmailDetail> GetAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<EmailDetail>("/emails/" + PathSegment.Encode(id, nameof(id)), null, options, cancellationToken);

    /// <inheritdoc cref="UpdateAsync(string, UpdateEmailRequest, RequestOptions, CancellationToken)"/>
    public Task<Email> UpdateAsync(string id, UpdateEmailRequest request, CancellationToken cancellationToken = default) =>
        UpdateAsync(id, request, null, cancellationToken);

    /// <summary>Reschedules a scheduled email. <c>PATCH /emails/{id}</c></summary>
    /// <param name="id">The email's id.</param>
    /// <param name="request">The new send time.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The email.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Email> UpdateAsync(string id, UpdateEmailRequest request, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PatchAsync<Email>("/emails/" + PathSegment.Encode(id, nameof(id)), IsentJson.Body(request, nameof(request)), options, cancellationToken);

    /// <inheritdoc cref="CancelAsync(string, RequestOptions, CancellationToken)"/>
    public Task<Email> CancelAsync(string id, CancellationToken cancellationToken = default) =>
        CancelAsync(id, null, cancellationToken);

    /// <summary>Cancels a scheduled email. <c>POST /emails/{id}/cancel</c></summary>
    /// <param name="id">The email's id.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The email.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<Email> CancelAsync(string id, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.PostAsync<Email>("/emails/" + PathSegment.Encode(id, nameof(id)) + "/cancel", null, options, cancellationToken);

    private async Task<SendEmailRequest> ResolveAttachmentsAsync(SendEmailRequest request, RequestOptions? options, CancellationToken cancellationToken)
    {
        if (request.Attachments is not { Count: > 0 } attachments)
        {
            return request;
        }

        var timeout = options?.Timeout ?? _http.Timeout;
        var resolved = await Task.WhenAll(attachments.Select(attachment =>
            attachment is null
                ? throw new IsentException(IsentErrorNames.InvalidAttachment, "An attachment is null.")
                : attachment.ResolveAsync(_http.HttpClient, timeout, cancellationToken))).ConfigureAwait(false);
        return request with { Attachments = resolved };
    }
}
