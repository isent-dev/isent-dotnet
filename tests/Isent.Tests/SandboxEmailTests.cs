using System;
using System.Threading.Tasks;

namespace Isent.Tests;

public class SandboxEmailTests
{
    [Fact]
    public async Task Simulate_reads_the_rendered_preview_and_unsigned_event_without_sending()
    {
        using var t = new TestClient(new StubHandler().Respond(200, """
            {
                "id":"em_test_1",
                "preview":{"subject":"Welcome","text":"Hi","html":null},
                "event":{"type":"email.received","created_at":"2026-12-01T00:00:00Z","data":{"email_id":"em_test_1","to":["zoe@example.com"]}}
            }
            """));
        var result = await t.Client.Emails.SimulateAsync(new SimulateEmailRequest
        {
            Event = "email.received",
            From = "a@example.com",
            To = "zoe@example.com",
            Subject = "Welcome",
            Text = "Hi",
        });

        var request = Assert.Single(t.Requests);
        Assert.Equal("/v1/sandbox/emails", request.PathAndQuery);
        Assert.Null(request.Header("Idempotency-Key"));
        Assert.Equal("em_test_1", result.Id);
        Assert.Equal("Welcome", result.Preview.Subject);
        Assert.Null(result.Preview.Html);
        Assert.Equal("email.received", result.Event.Type);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), result.Event.CreatedAt);
        Assert.Equal(result.Id, result.Event.Data["email_id"].GetString());
        Assert.Equal("zoe@example.com", result.Event.Data["to"][0].GetString());
    }
}
