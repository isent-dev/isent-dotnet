using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>Received attachments under <c>isent.ReceivedEmails.Attachments</c>.</summary>
public sealed class ReceivedEmailAttachmentsResource
{
    private readonly IsentHttp _http;

    internal ReceivedEmailAttachmentsResource(IsentHttp http)
    {
        _http = http;
    }

    /// <inheritdoc cref="DownloadAsync(string, string, RequestOptions, CancellationToken)"/>
    public Task<AttachmentDownload> DownloadAsync(string emailId, string attachmentId, CancellationToken cancellationToken = default) =>
        DownloadAsync(emailId, attachmentId, null, cancellationToken);

    /// <summary>Download a received file. <c>GET /received-emails/{id}/attachments/{attachment_id}</c></summary>
    /// <param name="emailId">The received email's id.</param>
    /// <param name="attachmentId">The id of an available attachment on that email.</param>
    /// <param name="options">Settings for this call, or null.</param>
    /// <param name="cancellationToken">Cancels the call and its retries.</param>
    /// <returns>The attachment bytes and response metadata.</returns>
    /// <exception cref="IsentException">The API or the client failed.</exception>
    public Task<AttachmentDownload> DownloadAsync(string emailId, string attachmentId, RequestOptions? options, CancellationToken cancellationToken = default) =>
        _http.GetAsync<AttachmentDownload>("/received-emails/" + PathSegment.Encode(emailId, nameof(emailId)) + "/attachments/" + PathSegment.Encode(attachmentId, nameof(attachmentId)), null, options, cancellationToken);
}
