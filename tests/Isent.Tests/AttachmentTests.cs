using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.Tests;

public class AttachmentTests
{
    private static readonly string HelloBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("hello"));

    private static async Task<System.Text.Json.Nodes.JsonNode> SendWith(TestClient t, params Attachment[] attachments)
    {
        await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c", Attachments = attachments });
        return t.Requests[^1].Json!["attachments"]!;
    }

    [Fact]
    public async Task Bytes_base64_files_and_streams_are_sent_as_base64()
    {
        var path = Path.Combine(Path.GetTempPath(), $"isent-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(path, "hello");
        try
        {
            using var t = new TestClient();
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes("hello"));
            var sent = await SendWith(t,
                Attachment.FromBytes(Encoding.UTF8.GetBytes("hello"), "a.txt", "text/plain"),
                Attachment.FromBase64(HelloBase64, "b.txt"),
                Attachment.FromFile(path),
                Attachment.FromStream(stream, "d.txt"));
            JsonAssert.Equal($$"""
                [
                  {"filename":"a.txt","content":"{{HelloBase64}}","content_type":"text/plain"},
                  {"filename":"b.txt","content":"{{HelloBase64}}"},
                  {"filename":"{{Path.GetFileName(path)}}","content":"{{HelloBase64}}"},
                  {"filename":"d.txt","content":"{{HelloBase64}}"}
                ]
                """, sent.ToJsonString());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Inline_ids_survive_resolution_without_changing_the_original_attachment()
    {
        using var t = new TestClient();
        var original = Attachment.FromBytes(Encoding.UTF8.GetBytes("hello"), "logo.png", "image/png");
        var inline = original.WithContentId("logo@example.com");
        Assert.Null(original.ContentId);
        Assert.Equal("logo@example.com", inline.ContentId);
        var sent = await SendWith(t, inline, inline.WithContentId(null));
        JsonAssert.Equal($$"""
            [
              {"filename":"logo.png","content":"{{HelloBase64}}","content_type":"image/png","content_id":"logo@example.com"},
              {"filename":"logo.png","content":"{{HelloBase64}}","content_type":"image/png"}
            ]
            """, sent.ToJsonString());
    }

    [Fact]
    public async Task Email_metadata_reads_optional_content_id_and_preserves_the_mime_type()
    {
        using var t = new TestClient(new StubHandler().Respond(200, """
            {"attachments":[
              {"filename":"logo.png","contentType":"image/png","content_id":"logo","size":5},
              {"filename":"invoice.pdf","contentType":"application/pdf","size":42}
            ]}
            """));
        var email = await t.Client.Emails.GetAsync("em_1");
        Assert.Equal("logo", email.Attachments[0].ContentId);
        Assert.Equal("image/png", email.Attachments[0].ContentType);
        Assert.Null(email.Attachments[1].ContentId);
        Assert.Equal("application/pdf", email.Attachments[1].ContentType);
    }

    [Fact]
    public async Task A_url_is_downloaded_with_its_name_and_type()
    {
        var handler = new StubHandler().Respond((request, _) =>
        {
            Assert.Equal("https://files.test/docs/invoice.pdf?x=1", request.RequestUri!.ToString());
            var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(Encoding.UTF8.GetBytes("hello")) };
            response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
            return Task.FromResult(response);
        });
        using var t = new TestClient(handler);
        var sent = await SendWith(t, Attachment.FromUrl(new Uri("https://files.test/docs/invoice.pdf?x=1")));
        JsonAssert.Equal($$"""[{"filename":"invoice.pdf","content":"{{HelloBase64}}","content_type":"application/pdf"}]""", sent.ToJsonString());
        Assert.Null(t.Requests[0].Header("Authorization")); // the API key is not sent to other hosts
    }

    [Fact]
    public async Task A_missing_file_is_invalid_attachment_and_nothing_is_sent()
    {
        using var t = new TestClient();
        var error = await Assert.ThrowsAsync<IsentException>(() =>
            t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c", Attachments = new[] { Attachment.FromFile("/no/such/file.pdf") } }));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
        Assert.Empty(t.Requests);
    }

    [Theory]
    [InlineData("not base64!")]
    [InlineData("abc")]
    public async Task Content_that_is_not_base64_is_invalid_attachment(string content)
    {
        using var t = new TestClient();
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromBase64(content, "a.txt")));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
    }

    [Fact]
    public async Task A_failed_download_is_invalid_attachment()
    {
        using var t = new TestClient(new StubHandler().Respond(404, "nope"));
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("https://files.test/a.pdf"))));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
        Assert.Contains("404", error.Message, StringComparison.Ordinal);

        var ftp = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("ftp://files.test/a.pdf"))));
        Assert.Equal(IsentErrorNames.InvalidAttachment, ftp.Name);
    }

    [Fact]
    public async Task A_slow_download_is_a_timeout_under_the_calls_timeout()
    {
        var handler = new StubHandler().Respond(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHandler.Response(200);
        });
        using var t = new TestClient(handler);
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Emails.SendAsync(
            new SendEmailRequest { To = "a@b.c", Attachments = new[] { Attachment.FromUrl(new Uri("https://files.test/a.pdf")) } },
            new RequestOptions { Timeout = TimeSpan.FromMilliseconds(50) }));
        Assert.Equal(IsentErrorNames.Timeout, error.Name);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task A_download_honours_cancellation()
    {
        using var cts = new CancellationTokenSource();
        var handler = new StubHandler().Respond(async (_, ct) =>
        {
            cts.Cancel();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHandler.Response(200);
        });
        using var t = new TestClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Emails.SendAsync(
            new SendEmailRequest { To = "a@b.c", Attachments = new[] { Attachment.FromUrl(new Uri("https://files.test/a.pdf")) } }, cts.Token));
    }

    [Fact]
    public async Task A_stream_that_fails_is_invalid_attachment()
    {
        using var t = new TestClient();
        var stream = new MemoryStream(new byte[] { 1 });
        await stream.DisposeAsync();
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromStream(stream, "a.bin")));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
    }

    [Fact]
    public void A_batch_email_has_no_attachments_or_scheduling()
    {
        // The API refuses both in a batch, so the batch's type does not offer them.
        Assert.Null(typeof(BatchEmailRequest).GetProperty("Attachments"));
        Assert.Null(typeof(BatchEmailRequest).GetProperty("ScheduledAt"));
        Assert.Contains(typeof(EmailsResource).GetMethods(), m => m.Name == "BatchAsync" && m.GetParameters()[0].ParameterType == typeof(IEnumerable<BatchEmailRequest>));
        Assert.DoesNotContain(typeof(EmailsResource).GetMethods(), m => m.Name == "BatchAsync" && m.GetParameters()[0].ParameterType == typeof(IEnumerable<SendEmailRequest>));
    }

    [Fact]
    public async Task A_null_batch_email_is_refused_before_sending()
    {
        using var t = new TestClient();
        await Assert.ThrowsAsync<ArgumentException>(() => t.Client.Emails.BatchAsync(new BatchEmailRequest[] { new() { To = "a@b.c" }, null! }));
        Assert.Empty(t.Requests);
    }

    private static HttpResponseMessage Redirect(string location, int status = 302)
    {
        var response = new HttpResponseMessage((System.Net.HttpStatusCode)status);
        response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
        return response;
    }

    private static HttpResponseMessage Bytes(int length, bool declareLength)
    {
        var content = new StreamContent(new MemoryStream(new byte[length]));
        content.Headers.ContentLength = declareLength ? length : null;
        return new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = content };
    }

    [Fact]
    public async Task Redirects_are_followed_to_http_or_https()
    {
        var handler = new StubHandler()
            .Respond((_, _) => Task.FromResult(Redirect("https://cdn.test/files/a.pdf", 301)))
            .Respond((_, _) => Task.FromResult(Redirect("/files/b.pdf", 307)))
            .Respond(200, "hello");
        using var t = new TestClient(handler);
        var sent = await SendWith(t, Attachment.FromUrl(new Uri("http://files.test/a.pdf")));
        Assert.Equal(HelloBase64, sent[0]!["content"]!.GetValue<string>());
        Assert.Equal("a.pdf", sent[0]!["filename"]!.GetValue<string>());
        Assert.Equal("https://cdn.test/files/b.pdf", t.Requests[2].Uri.ToString());
    }

    [Theory]
    [InlineData("http://files.test/a.pdf")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://files.test/a.pdf")]
    public async Task A_redirect_never_leaves_https(string location)
    {
        using var t = new TestClient(new StubHandler().Respond((_, _) => Task.FromResult(Redirect(location))));
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("https://files.test/a.pdf"))));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
        Assert.Contains("redirects from https", error.Message, StringComparison.Ordinal);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Redirects_stop_after_ten()
    {
        var handler = new StubHandler();
        for (var i = 0; i < 12; i++)
        {
            handler.Respond((_, _) => Task.FromResult(Redirect("/again")));
        }

        using var t = new TestClient(handler);
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("https://files.test/a.pdf"))));
        Assert.Contains("too many redirects", error.Message, StringComparison.Ordinal);
        Assert.Equal(11, t.Requests.Count);
    }

    [Fact]
    public async Task A_redirect_your_own_HttpClient_followed_unchecked_is_refused()
    {
        // HttpClientHandler with AllowAutoRedirect follows a redirect before the client can check it.
        using var t = new TestClient(new StubHandler().Respond((request, _) =>
        {
            request.RequestUri = new Uri("http://downgraded.test/a.pdf");
            var response = StubHandler.Response(200, "hello");
            response.RequestMessage = request;
            return Task.FromResult(response);
        }));
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("https://files.test/a.pdf"))));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
        Assert.Contains("AllowAutoRedirect = false", error.Message, StringComparison.Ordinal);
        Assert.Single(t.Requests);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_download_over_the_api_limit_stops(bool declareLength)
    {
        var size = (int)Attachment.MaxDownloadBytes + 1;
        using var t = new TestClient(new StubHandler().Respond((_, _) => Task.FromResult(Bytes(size, declareLength))));
        var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(new Uri("https://files.test/big.bin"))));
        Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
        Assert.Contains("over 3 MB", error.Message, StringComparison.Ordinal);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task A_download_at_the_api_limit_is_sent()
    {
        var size = (int)Attachment.MaxDownloadBytes;
        using var t = new TestClient(new StubHandler().Respond((_, _) => Task.FromResult(Bytes(size, declareLength: false))));
        var sent = await SendWith(t, Attachment.FromUrl(new Uri("https://files.test/exact.bin")));
        Assert.Equal(size, Convert.FromBase64String(sent[0]!["content"]!.GetValue<string>()).Length);
    }

    [Fact]
    public void Arguments_are_checked()
    {
        Assert.Throws<ArgumentNullException>(() => Attachment.FromBytes(null!, "a"));
        Assert.Throws<ArgumentNullException>(() => Attachment.FromUrl(null!));
        Assert.Throws<ArgumentNullException>(() => Attachment.FromStream(null!, "a"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("logo")]
    public void Attachments_round_trip_through_json(string? contentId)
    {
        var attachment = Attachment.FromBase64(HelloBase64, "a.txt", "text/plain").WithContentId(contentId);
        var json = System.Text.Json.JsonSerializer.Serialize(attachment, Isent.Internal.IsentJson.Options);
        var back = System.Text.Json.JsonSerializer.Deserialize<Attachment>(json, Isent.Internal.IsentJson.Options)!;
        Assert.Equal(("a.txt", HelloBase64, "text/plain"), (back.Filename, back.Content, back.ContentType));
        Assert.Equal(contentId, back.ContentId);
    }

    [Fact]
    public async Task Download_errors_redact_signed_query_userinfo_path_and_fragment()
    {
        var signed = new Uri("https://user:pass@files.test/dl/tok_path_secret/a.pdf?X-Amz-Signature=secret_sig#frag");
        var handler = new StubHandler()
            .Respond(403, "forbidden")
            .Respond((_, _) => throw new HttpRequestException($"failed GET {signed}"))
            .Respond((_, _) => throw new IsentException("network_error", $"transport leaked {signed}", innerException: new InvalidOperationException($"{signed}")))
            .Respond((_, _) => Task.FromResult<HttpResponseMessage>(new ThrowingDisposeResponse(System.Net.HttpStatusCode.OK, signed)))
            .Respond((_, _) => Task.FromResult<HttpResponseMessage>(new ThrowingDisposeResponse(System.Net.HttpStatusCode.Forbidden, signed)));
        using var t = new TestClient(handler);
        for (var i = 0; i < 5; i++)
        {
            var error = await Assert.ThrowsAsync<IsentException>(() => SendWith(t, Attachment.FromUrl(signed)));
            Assert.Equal(IsentErrorNames.InvalidAttachment, error.Name);
            Assert.Null(error.InnerException);
            Assert.Contains("https://files.test", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("tok_path_secret", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("/a.pdf", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("secret_sig", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("user:pass", error.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("#frag", error.Message, StringComparison.Ordinal);
        }

        var ftpBad = await Assert.ThrowsAsync<IsentException>(() =>
            SendWith(t, Attachment.FromUrl(new Uri("ftp://user:pass@files.test/a.pdf?sig=secret_sig"))));
        Assert.DoesNotContain("user:pass", ftpBad.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret_sig", ftpBad.Message, StringComparison.Ordinal);

        var outOfRangeHandler = new StubHandler()
            .Respond((_, _) => Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)0)))
            .Respond((_, _) => Task.FromResult(new HttpResponseMessage((System.Net.HttpStatusCode)99)));
        using var tOutOfRange = new TestClient(outOfRangeHandler);
        for (var i = 0; i < 2; i++)
        {
            var err = await Assert.ThrowsAsync<IsentException>(() => SendWith(tOutOfRange, Attachment.FromUrl(signed)));
            Assert.Equal(IsentErrorNames.InvalidAttachment, err.Name);
            Assert.Equal("Could not fetch the attachment https://files.test.", err.Message);
        }

        var finalTokenAtt = Attachment.FromUrl(
            new Uri("https://user:pass@files.test/dl/tok_final_segment?X-Amz-Signature=secret_sig#frag"));
        var debugStr = finalTokenAtt.ToString() ?? string.Empty;
        Assert.DoesNotContain("tok_final_segment", debugStr, StringComparison.Ordinal);
        Assert.DoesNotContain("secret_sig", debugStr, StringComparison.Ordinal);
        Assert.DoesNotContain("user:pass", debugStr, StringComparison.Ordinal);
        Assert.DoesNotContain("#frag", debugStr, StringComparison.Ordinal);
    }

    private sealed class ThrowingDisposeResponse : HttpResponseMessage
    {
        private readonly Uri _signed;

        public ThrowingDisposeResponse(System.Net.HttpStatusCode statusCode, Uri signed)
            : base(statusCode)
        {
            _signed = signed;
            Content = new StringContent("body");
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            throw new InvalidOperationException($"Dispose leaked {_signed}");
        }
    }
}
