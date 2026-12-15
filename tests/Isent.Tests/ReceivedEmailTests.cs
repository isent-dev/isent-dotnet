using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace Isent.Tests;

public class ReceivedEmailTests
{
    [Fact]
    public async Task Get_reads_message_headers_and_attachment_availability()
    {
        using var t = new TestClient(new StubHandler().Respond(200, """
            {
                "object":"email","id":"em_1","direction":"inbound","domain_id":null,
                "from":"zoe@example.com","to":["help@example.com"],"subject":"Hello",
                "envelope_recipient":"help+1@example.com","received_at":"2026-12-01T00:00:00Z",
                "cc":[],"reply_to":["replies@example.com"],"text":"Hi","html":null,
                "headers":{"X-Trace-ID":"123"},"message_id":"<abc>","in_reply_to":"<def>","error":null,
                "attachments":[
                    {"id":"att_1","filename":"one.bin","content_type":"application/octet-stream","size":3,"content_id":null,"disposition":"attachment","available":true},
                    {"id":null,"filename":"gone.bin","content_type":"application/octet-stream","size":5,"content_id":null,"disposition":null,"available":false}
                ]
            }
            """));

        var email = await t.Client.ReceivedEmails.GetAsync("em/a?");
        Assert.Equal("/v1/received-emails/em%2Fa%3F", Assert.Single(t.Requests).PathAndQuery);
        Assert.Equal("help+1@example.com", email.EnvelopeRecipient);
        Assert.Equal(TimeSpan.Zero, email.ReceivedAt.Offset);
        Assert.Equal("replies@example.com", Assert.Single(email.ReplyTo));
        Assert.Equal("Hi", email.Text);
        Assert.Null(email.Html);
        Assert.Equal("123", email.Headers["X-Trace-ID"]);
        Assert.Equal("123", email.Header("x-trace-id"));
        Assert.Equal("<def>", email.InReplyTo);
        Assert.True(email.Attachments[0].Available);
        Assert.Equal("att_1", email.Attachments[0].Id);
        Assert.Equal(3, email.Attachments[0].Size);
        Assert.False(email.Attachments[1].Available);
        Assert.Null(email.Attachments[1].Id);
    }

    [Fact]
    public async Task Download_preserves_raw_bytes_including_an_empty_file_and_response_headers()
    {
        var bytes = new byte[] { 0, 255, 128, 13, 10 };
        using var t = new TestClient(new StubHandler()
            .Respond(503, """{"name":"internal_server_error","message":"Try again"}""")
            .Respond((_, _) => Task.FromResult(FileResponse(bytes)))
            .Respond((_, _) => Task.FromResult(FileResponse(Array.Empty<byte>()))));

        var attachment = await t.Client.ReceivedEmails.Attachments.DownloadAsync("em/1", "att?#");
        Assert.Equal(bytes, attachment.Content.ToArray());
        Assert.Equal("attachment; filename=doc.bin", attachment.Response!.Header("Content-Disposition"));
        Assert.Single(t.Delays);
        Assert.All(t.Requests, request =>
        {
            Assert.Equal("/v1/received-emails/em%2F1/attachments/att%3F%23", request.PathAndQuery);
            Assert.Equal("application/octet-stream", request.Header("Accept"));
        });

        var empty = await t.Client.ReceivedEmails.Attachments.DownloadAsync("em_1", "att_2");
        Assert.True(empty.Content.IsEmpty);
    }

    [Fact]
    public async Task Download_uses_standard_json_errors_and_rejects_bad_ids()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(404, """{"name":"not_found","message":"Expired"}""", new Dictionary<string, string> { ["x-request-id"] = "r1" }));
        var files = t.Client.ReceivedEmails.Attachments;
        await Assert.ThrowsAsync<ArgumentException>(() => files.DownloadAsync("..", "att_1"));
        await Assert.ThrowsAsync<ArgumentException>(() => files.DownloadAsync("em_1", " "));
        var error = await Assert.ThrowsAsync<IsentException>(() => files.DownloadAsync("em_1", "att_1"));
        Assert.Equal(IsentErrorNames.NotFound, error.Name);
        Assert.Equal(404, error.StatusCode);
        Assert.Equal("Expired", error.Message);
        Assert.Equal("r1", error.RequestId);
        Assert.Single(t.Requests);
    }

    private static HttpResponseMessage FileResponse(byte[] bytes)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        response.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileName = "doc.bin" };
        return response;
    }
}
