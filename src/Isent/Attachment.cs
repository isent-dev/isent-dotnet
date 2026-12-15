using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent;

/// <summary>
/// A file attached to an email, sent as base64. Create one from bytes, base64 text, a file path, a stream or a URL.
/// Files, streams and URLs are read when the email is sent, within the call's timeout and cancellation; a failure is an
/// <see cref="IsentException"/> named <c>invalid_attachment</c> (or <c>timeout</c> when a download takes too long).
/// </summary>
[JsonConverter(typeof(AttachmentJsonConverter))]
public sealed class Attachment
{
    private static readonly char[] PathSeparators = { '/', '\\' };

    /// <summary>The most a URL attachment may hold, in bytes: the API's limit for the attachments of one email (3 MB).</summary>
    internal const long MaxDownloadBytes = 3L * 1024 * 1024;

    private const int MaxRedirects = 10;

    private readonly byte[]? _bytes;
    private readonly string? _path;
    private readonly Stream? _stream;
    private readonly Uri? _url;

    private Attachment(string? filename, string? contentType, string? content = null, byte[]? bytes = null, string? path = null, Stream? stream = null, Uri? url = null)
    {
        Filename = filename;
        ContentType = contentType;
        Content = content;
        _bytes = bytes;
        _path = path;
        _stream = stream;
        _url = url;
    }

    /// <summary>The file name the recipient sees; for files and URLs it defaults to the last path segment.</summary>
    public string? Filename { get; }

    /// <summary>The MIME type, such as <c>application/pdf</c>; for URLs it defaults to the response's type.</summary>
    public string? ContentType { get; }

    /// <summary>The bare Content-ID of an inline attachment, or null for a regular attachment.</summary>
    public string? ContentId { get; private init; }

    /// <summary>Sets the inline Content-ID on a copy of this attachment. Reference it in HTML as <c>cid:logo</c>.</summary>
    /// <param name="contentId">A unique ID for this email, 1 to 78 characters, optionally ending in <c>@domain</c>.
    /// Omit angle brackets and <c>cid:</c>. Pass null to remove the ID.</param>
    /// <returns>An attachment using the same content source, including the same stream for <see cref="FromStream"/>.</returns>
    public Attachment WithContentId(string? contentId) =>
        new(Filename, ContentType, Content, _bytes, _path, _stream, _url) { ContentId = contentId };

    /// <summary>The content as base64, once known: set for <see cref="FromBase64"/> and after the email is sent.</summary>
    public string? Content { get; }

    /// <summary>An attachment from bytes.</summary>
    /// <param name="content">The file's bytes.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="contentType">The MIME type, or null.</param>
    /// <returns>The attachment.</returns>
    public static Attachment FromBytes(byte[] content, string filename, string? contentType = null) =>
        new(filename, contentType, bytes: content ?? throw new ArgumentNullException(nameof(content)));

    /// <summary>An attachment from base64 text.</summary>
    /// <param name="content">The file's content as base64.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="contentType">The MIME type, or null.</param>
    /// <returns>The attachment.</returns>
    public static Attachment FromBase64(string content, string filename, string? contentType = null) =>
        new(filename, contentType, content: content ?? throw new ArgumentNullException(nameof(content)));

    /// <summary>An attachment read from a file when the email is sent.</summary>
    /// <param name="path">The file's path.</param>
    /// <param name="filename">The file name; default the path's last segment.</param>
    /// <param name="contentType">The MIME type, or null.</param>
    /// <returns>The attachment.</returns>
    public static Attachment FromFile(string path, string? filename = null, string? contentType = null) =>
        new(filename, contentType, path: path ?? throw new ArgumentNullException(nameof(path)));

    /// <summary>
    /// An attachment read from a stream (from its current position to the end) when the email is sent. The stream is
    /// not disposed.
    /// </summary>
    /// <param name="content">The stream.</param>
    /// <param name="filename">The file name.</param>
    /// <param name="contentType">The MIME type, or null.</param>
    /// <returns>The attachment.</returns>
    public static Attachment FromStream(Stream content, string filename, string? contentType = null) =>
        new(filename, contentType, stream: content ?? throw new ArgumentNullException(nameof(content)));

    /// <summary>
    /// An attachment downloaded (GET, without your API key) when the email is sent. Up to 10 redirects are followed,
    /// each checked before it is requested: to http or https, never from https to http. A download over 3 MB, the
    /// API's limit, fails, and so does one an HttpClient of your own redirected by itself (AllowAutoRedirect).
    /// </summary>
    /// <param name="url">An absolute http or https URL.</param>
    /// <param name="filename">The file name; default the URL's last path segment.</param>
    /// <param name="contentType">The MIME type; default the response's.</param>
    /// <returns>The attachment.</returns>
    public static Attachment FromUrl(Uri url, string? filename = null, string? contentType = null) =>
        new(filename, contentType, url: url ?? throw new ArgumentNullException(nameof(url)));

    /// <summary>The attachment with its content as base64, reading or downloading it first.</summary>
    internal async Task<Attachment> ResolveAsync(HttpClient http, TimeSpan timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var filename = Filename;
        var contentType = ContentType;
        string content;
        if (Content is not null)
        {
            content = Content.Trim();
            if (!IsBase64(content))
            {
                throw Invalid($"The content of attachment {filename ?? "(no name)"} is not base64.");
            }
        }
        else if (_bytes is not null)
        {
            content = Convert.ToBase64String(_bytes);
        }
        else if (_path is not null)
        {
            content = Convert.ToBase64String(await ReadFileAsync(_path, timeout, cancellationToken).ConfigureAwait(false));
            filename ??= LastSegment(_path);
        }
        else if (_stream is not null)
        {
            content = Convert.ToBase64String(await ReadStreamAsync(_stream, $"stream {filename}", timeout, cancellationToken).ConfigureAwait(false));
        }
        else
        {
            var (bytes, type) = await DownloadAsync(http, _url!, timeout, cancellationToken).ConfigureAwait(false);
            content = Convert.ToBase64String(bytes);
            filename ??= UrlFilename(_url!);
            contentType ??= type;
        }

        if (string.IsNullOrEmpty(filename))
        {
            throw Invalid("An attachment needs a filename.");
        }

        return new Attachment(filename, contentType, content: content) { ContentId = ContentId };
    }

    private static async Task<byte[]> ReadFileAsync(string path, TimeSpan timeout, CancellationToken cancellationToken)
    {
        FileStream file;
        try
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw Invalid($"Could not read the attachment {path}: {e.Message}", e);
        }

        using (file)
        {
            return await ReadStreamAsync(file, path, timeout, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<byte[]> ReadStreamAsync(Stream stream, string what, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var timeoutSource = Linked(timeout, cancellationToken);
        try
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, 81920, timeoutSource.Token).ConfigureAwait(false);
            return buffer.ToArray();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException e)
        {
            throw TimedOut($"Reading the attachment {what} took over {IsentHttp.Describe(timeout)}.", e);
        }
        catch (Exception e) when (e is IOException or NotSupportedException or ObjectDisposedException or UnauthorizedAccessException)
        {
            throw Invalid($"Could not read the attachment {what}: {e.Message}", e);
        }
    }

    private static async Task<(byte[] Bytes, string? ContentType)> DownloadAsync(HttpClient http, Uri url, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (!url.IsAbsoluteUri || !IsHttp(url))
        {
            throw Invalid($"The attachment URL {Shown(url)} is not an absolute http or https URL.");
        }

        var shown = Shown(url);
        using var timeoutSource = Linked(timeout, cancellationToken);
        var current = url;
        for (var redirects = 0; ; redirects++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            HttpResponseMessage response;
            try
            {
                response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeoutSource.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
            catch (OperationCanceledException)
            {
                throw TimedOut($"Downloading the attachment {shown} took over {IsentHttp.Describe(timeout)}.", null);
            }
            catch (Exception)
            {
                throw Invalid($"Could not fetch the attachment {shown}.");
            }

            IsentException? ownError = null;
            IsentException Own(IsentException error)
            {
                ownError = error;
                return error;
            }

            try
            {
                using (response)
                {
                    // Redirects are followed here, one hop at a time, each checked before it is requested. An HttpClient of
                    // your own whose handler follows them itself (AllowAutoRedirect) has requested hops nobody checked.
                    if (response.RequestMessage?.RequestUri is { } reached && reached != current)
                    {
                        throw Own(Invalid(
                            $"Could not fetch the attachment {shown}: the HttpClient followed a redirect itself. The client follows "
                            + "attachment redirects one by one and checks each: give the HttpClient a handler with AllowAutoRedirect = false."));
                    }

                    var status = (int)response.StatusCode;
                    if (status is < 100 or > 999)
                    {
                        throw Own(Invalid($"Could not fetch the attachment {shown}."));
                    }

                    if ((status is 301 or 302 or 303 or 307 or 308) && response.Headers.Location is { } location)
                    {
                        if (redirects == MaxRedirects)
                        {
                            throw Own(Invalid($"Could not fetch the attachment {shown}: too many redirects."));
                        }

                        Uri next;
                        try
                        {
                            next = location.IsAbsoluteUri ? location : new Uri(current, location);
                        }
                        catch (UriFormatException)
                        {
                            throw Own(Invalid($"Could not fetch the attachment {shown}: it redirects to an invalid URL."));
                        }

                        if (Downgrades(current, next))
                        {
                            throw Own(Invalid($"Could not fetch the attachment {shown}: it redirects from {current.Scheme} to {next.Scheme}."));
                        }

                        current = next;
                        continue;
                    }

                    if (status is < 200 or >= 300)
                    {
                        throw Own(Invalid($"Could not fetch the attachment {shown}: HTTP {status}."));
                    }

                    var content = response.Content ?? throw Own(Invalid($"Could not fetch the attachment {shown}."));
                    if (content.Headers.ContentLength > MaxDownloadBytes)
                    {
                        throw Own(TooLarge(url));
                    }

                    var bytes = await ReadCappedAsync(content, url, shown, timeout, Own, timeoutSource.Token, cancellationToken).ConfigureAwait(false);
                    return (bytes, content.Headers.ContentType?.MediaType);
                }
            }
            catch (IsentException ex) when (ReferenceEquals(ex, ownError))
            {
                throw;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                cancellationToken.ThrowIfCancellationRequested();
                throw;
            }
            catch (OperationCanceledException)
            {
                if (ownError is not null)
                {
                    throw ownError;
                }

                throw TimedOut($"Downloading the attachment {shown} took over {IsentHttp.Describe(timeout)}.", null);
            }
            catch (Exception)
            {
                if (ownError is not null)
                {
                    throw ownError;
                }

                throw Invalid($"Could not fetch the attachment {shown}.");
            }
        }
    }

    /// <summary>The body, read up to <see cref="MaxDownloadBytes"/>; past that the download stops.</summary>
    private static async Task<byte[]> ReadCappedAsync(
        HttpContent content,
        Uri url,
        string shown,
        TimeSpan timeout,
        Func<IsentException, IsentException> own,
        CancellationToken linkedToken,
        CancellationToken callerToken)
    {
        bool exceeded = false;
        try
        {
#if NET5_0_OR_GREATER
            using var stream = await content.ReadAsStreamAsync(linkedToken).ConfigureAwait(false);
#else
            using var stream = await content.ReadAsStreamAsync().ConfigureAwait(false);
#endif
            using var buffer = new MemoryStream();
            var chunk = new byte[81920];
            while (true)
            {
#if NET5_0_OR_GREATER
                var read = await stream.ReadAsync(chunk.AsMemory(), linkedToken).ConfigureAwait(false);
#else
                var read = await stream.ReadAsync(chunk, 0, chunk.Length, linkedToken).ConfigureAwait(false);
#endif
                if (read == 0)
                {
                    return buffer.ToArray();
                }

                if (buffer.Length + read > MaxDownloadBytes)
                {
                    exceeded = true;
                    break;
                }

                buffer.Write(chunk, 0, read);
            }
        }
        catch (OperationCanceledException) when (callerToken.IsCancellationRequested)
        {
            callerToken.ThrowIfCancellationRequested();
            throw;
        }
        catch (OperationCanceledException)
        {
            throw own(TimedOut($"Downloading the attachment {shown} took over {IsentHttp.Describe(timeout)}.", null));
        }
        catch (Exception)
        {
            throw own(Invalid($"Could not fetch the attachment {shown}."));
        }

        if (exceeded)
        {
            throw own(TooLarge(url));
        }

        return Array.Empty<byte>();
    }

    private static bool IsHttp(Uri url) => url.Scheme == Uri.UriSchemeHttp || url.Scheme == Uri.UriSchemeHttps;

    /// <summary>A redirect to anything but http or https, or from https to http.</summary>
    private static bool Downgrades(Uri from, Uri to) =>
        !to.IsAbsoluteUri || !IsHttp(to) || (from.Scheme == Uri.UriSchemeHttps && to.Scheme != Uri.UriSchemeHttps);

    internal static string Shown(Uri url)
    {
        if (!url.IsAbsoluteUri || !IsHttp(url))
        {
            return "<invalid-url>";
        }

        return url.GetComponents(UriComponents.SchemeAndServer, UriFormat.UriEscaped);
    }

    private static IsentException TooLarge(Uri url) =>
        Invalid($"The attachment {Shown(url)} is over 3 MB, the most the API accepts for the attachments of one email.");

    private static CancellationTokenSource Linked(TimeSpan timeout, CancellationToken cancellationToken)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (timeout != Timeout.InfiniteTimeSpan)
        {
            source.CancelAfter(timeout);
        }

        return source;
    }

    private static bool IsBase64(string value)
    {
        if (value.Length % 4 != 0)
        {
            return false;
        }

        try
        {
            Convert.FromBase64String(value);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static string LastSegment(string path)
    {
        var parts = path.Split(PathSeparators, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 0 ? "" : parts[parts.Length - 1];
    }

    private static string UrlFilename(Uri url) => Uri.UnescapeDataString(LastSegment(url.AbsolutePath));

    private static IsentException Invalid(string message, Exception? cause = null) =>
        new(IsentErrorNames.InvalidAttachment, message, innerException: cause);

    private static IsentException TimedOut(string message, Exception? cause = null) =>
        new(IsentErrorNames.Timeout, message, innerException: cause);
}

/// <summary>Writes an attachment as the API takes it: <c>{ filename, content, content_type, content_id }</c>.</summary>
internal sealed class AttachmentJsonConverter : JsonConverter<Attachment>
{
    public override Attachment? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        var root = document.RootElement;
        var filename = root.TryGetProperty("filename", out var f) ? f.GetString() : null;
        var content = root.TryGetProperty("content", out var c) ? c.GetString() : null;
        var contentType = root.TryGetProperty("content_type", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
        var attachment = Attachment.FromBase64(content ?? "", filename ?? "", contentType);
        return root.TryGetProperty("content_id", out var id) && id.ValueKind == JsonValueKind.String
            ? attachment.WithContentId(id.GetString())
            : attachment;
    }

    public override void Write(Utf8JsonWriter writer, Attachment value, JsonSerializerOptions options)
    {
        if (value.Content is null)
        {
            throw new InvalidOperationException("An attachment must be read before it is serialized; the client does this when it sends.");
        }

        writer.WriteStartObject();
        writer.WriteString("filename", value.Filename);
        writer.WriteString("content", value.Content);
        if (value.ContentType is not null)
        {
            writer.WriteString("content_type", value.ContentType);
        }

        if (value.ContentId is not null)
        {
            writer.WriteString("content_id", value.ContentId);
        }

        writer.WriteEndObject();
    }
}
