using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Isent.Tests;

public class WebhookTests
{
    private static readonly JsonDocument Vectors = Repo.Read("tests", "contract", "webhook-vectors.json");
    private static readonly string Secret = Vectors.RootElement.GetProperty("secret").GetString()!;

    public static TheoryData<string> Cases()
    {
        var data = new TheoryData<string>();
        foreach (var c in Vectors.RootElement.GetProperty("cases").EnumerateArray())
        {
            data.Add(c.GetProperty("name").GetString()!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Passes_the_shared_vectors(string name)
    {
        var c = Vectors.RootElement.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        var verifier = new WebhookVerifier(Secret, TimeSpan.FromSeconds(Vectors.RootElement.GetProperty("tolerance").GetInt32()))
        {
            Clock = () => DateTimeOffset.FromUnixTimeSeconds(c.GetProperty("now").GetInt64()),
        };
        var headers = c.GetProperty("headers").EnumerateObject().ToDictionary(h => h.Name, h => h.Value.GetString()!);
        var payload = c.GetProperty("payload").GetString()!;
        var expect = c.GetProperty("expect").GetString();
        if (expect == "valid")
        {
            var evt = verifier.Verify(payload, headers);
            Assert.Equal(JsonDocument.Parse(payload).RootElement.GetProperty("type").GetString(), evt.Type);
            Assert.IsNotType<UnknownWebhookEvent>(evt);
            // The same as bytes, and with header names in another case.
            var upper = headers.ToDictionary(h => h.Key.ToUpperInvariant(), h => h.Value);
            Assert.Equal(evt.Type, verifier.Verify(Encoding.UTF8.GetBytes(payload), upper).Type);
        }
        else
        {
            var error = Assert.Throws<WebhookVerificationException>(() => verifier.Verify(payload, headers));
            Assert.Equal(expect, error.ReasonCode);
        }
    }

    [Fact]
    public void Sign_produces_what_Verify_accepts_and_the_vectors_signature()
    {
        var valid = Vectors.RootElement.GetProperty("cases")[0];
        var headers = valid.GetProperty("headers");
        var verifier = new WebhookVerifier(Secret);
        var timestamp = DateTimeOffset.FromUnixTimeSeconds(long.Parse(headers.GetProperty("webhook-timestamp").GetString()!, System.Globalization.CultureInfo.InvariantCulture));
        var signature = verifier.Sign(headers.GetProperty("webhook-id").GetString()!, timestamp, valid.GetProperty("payload").GetString()!);
        Assert.Equal(headers.GetProperty("webhook-signature").GetString(), signature);

        var body = """{"type":"contact.created","created_at":"2026-12-03T00:00:00Z","data":{"id":"con_1","email":"a@b.c","properties":{"plan_tier":"pro"}}}""";
        var now = DateTimeOffset.UtcNow;
        var evt = verifier.Verify(body, new Dictionary<string, string>
        {
            ["webhook-id"] = "msg_1",
            ["webhook-timestamp"] = now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["webhook-signature"] = "v1,bm90IGl0 " + verifier.Sign("msg_1", now, body),
        });
        var created = Assert.IsType<ContactCreatedEvent>(evt);
        Assert.Equal("con_1", created.Data.Id);
        Assert.Equal("pro", created.Data.Properties["plan_tier"].GetString());
    }

    [Fact]
    public void Every_event_type_parses_to_its_class_and_unknown_types_are_kept()
    {
        var verifier = new WebhookVerifier(Secret);
        foreach (var (type, clr) in WebhookVerifier.KnownEventTypes)
        {
            var evt = Verify(verifier, $$$"""{"type":"{{{type}}}","created_at":"2026-12-03T00:00:00Z","data":{}}""");
            Assert.IsType(clr, evt);
            Assert.Equal(type, evt.Type);
            Assert.Equal(new DateTimeOffset(2026, 12, 3, 0, 0, 0, TimeSpan.Zero), evt.CreatedAt);
        }

        var unknown = Assert.IsType<UnknownWebhookEvent>(Verify(verifier, """{"type":"invoice.paid","created_at":"2026-12-03T00:00:00Z","data":{"amount_due":5}}"""));
        Assert.Equal("invoice.paid", unknown.Type);
        Assert.Equal(5, unknown.Data.GetProperty("amount_due").GetInt32());
    }

    [Fact]
    public void Event_data_is_typed()
    {
        var verifier = new WebhookVerifier(Secret);
        var bounced = Assert.IsType<EmailBouncedEvent>(Verify(verifier,
            """{"type":"email.bounced","created_at":"2026-12-03T00:00:00Z","data":{"email_id":"em_1","from":"a@acme.com","to":["b@c.d"],"subject":"Hi","tags":[{"name":"k","value":"v"}],"broadcast_id":null,"created_at":"2026-12-03T00:00:00Z","event":{"bounceType":"Permanent","bounceSubType":"General","recipients":["b@c.d"]}}}"""));
        Assert.Equal("em_1", bounced.Data.EmailId);
        Assert.Equal(new EmailTag("k", "v"), bounced.Data.Tags[0]);
        Assert.Equal("Permanent", bounced.Data.Event!.BounceType);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[1]")]
    [InlineData("""{"created_at":"2026-12-03T00:00:00Z"}""")]
    public void A_payload_that_is_not_an_event_is_invalid_payload(string body)
    {
        var verifier = new WebhookVerifier(Secret);
        var error = Assert.Throws<WebhookVerificationException>(() => Verify(verifier, body));
        Assert.Equal(WebhookVerificationReason.InvalidPayload, error.Reason);
        Assert.Equal("invalid_payload", error.ReasonCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("secret")]
    [InlineData("whsec_")]
    [InlineData("whsec_not*base64")]
    public void A_bad_secret_is_invalid_secret(string secret)
    {
        var error = Assert.Throws<WebhookVerificationException>(() => new WebhookVerifier(secret));
        Assert.Equal(WebhookVerificationReason.InvalidSecret, error.Reason);
    }

    [Theory]
    [InlineData("12a")]
    [InlineData("-5")]
    [InlineData("1.5")]
    public void A_timestamp_that_is_not_unix_seconds_is_invalid_timestamp(string timestamp)
    {
        var verifier = new WebhookVerifier(Secret);
        var error = Assert.Throws<WebhookVerificationException>(() => verifier.Verify("{}", new Dictionary<string, string>
        {
            ["webhook-id"] = "msg_1",
            ["webhook-timestamp"] = timestamp,
            ["webhook-signature"] = "v1,AAAA",
        }));
        Assert.Equal(WebhookVerificationReason.InvalidTimestamp, error.Reason);
    }

    [Fact]
    public void The_client_verifies_too()
    {
        using var t = new TestClient();
        var verifier = new WebhookVerifier(Secret);
        var body = """{"type":"domain.deleted","created_at":"2026-12-03T00:00:00Z","data":{"id":"dom_1"}}""";
        var now = DateTimeOffset.UtcNow;
        var evt = t.Client.Webhooks.Verify(body, new Dictionary<string, string>
        {
            ["webhook-id"] = "msg_1",
            ["webhook-timestamp"] = now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["webhook-signature"] = verifier.Sign("msg_1", now, body),
        }, Secret);
        Assert.Equal("dom_1", Assert.IsType<DomainDeletedEvent>(evt).Data.Id);
    }

    private static WebhookEvent Verify(WebhookVerifier verifier, string body)
    {
        var now = DateTimeOffset.UtcNow;
        return verifier.Verify(body, name => name switch
        {
            "webhook-id" => "msg_1",
            "webhook-timestamp" => now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture),
            "webhook-signature" => verifier.Sign("msg_1", now, body),
            _ => null,
        });
    }

    [Fact]
    public void Multi_value_VerifyHeaders_rejects_repeated_id_and_timestamp_and_accepts_rotated_signatures()
    {
        var verifier = new WebhookVerifier(Secret);
        var now = DateTimeOffset.UtcNow;
        var ts = now.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var body = """{"type":"email.sent","created_at":"2026-12-03T00:00:00Z","data":{}}""";
        var sig = verifier.Sign("msg_1", now, body);

        var dupId = Assert.Throws<WebhookVerificationException>(() =>
            verifier.VerifyHeaders(body, name => name switch
            {
                "webhook-id" => new[] { "msg_", "1" },
                "webhook-timestamp" => new[] { ts },
                "webhook-signature" => new[] { sig },
                _ => null,
            }));
        Assert.Equal(WebhookVerificationReason.InvalidSignature, dupId.Reason);

        var dupTs = Assert.Throws<WebhookVerificationException>(() =>
            verifier.VerifyHeaders(body, name => name switch
            {
                "webhook-id" => new[] { "msg_1" },
                "webhook-timestamp" => new[] { ts, ts },
                "webhook-signature" => new[] { sig },
                _ => null,
            }));
        Assert.Equal(WebhookVerificationReason.InvalidTimestamp, dupTs.Reason);

        var ok = verifier.VerifyHeaders(body, name => name switch
        {
            "webhook-id" => new[] { "msg_1" },
            "webhook-timestamp" => new[] { ts },
            "webhook-signature" => new[] { "v1,AAAA", sig },
            _ => null,
        });
        Assert.Equal("email.sent", ok.Type);
    }
}
