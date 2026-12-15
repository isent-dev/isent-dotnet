using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Isent.Internal;

namespace Isent.Tests;

public class SerializationTests
{
    private static readonly Type[] UpdateRequests = typeof(IsentClient).Assembly.GetExportedTypes()
        .Where(t => t.Name.StartsWith("Update", StringComparison.Ordinal) && t.Name.EndsWith("Request", StringComparison.Ordinal))
        .OrderBy(t => t.Name)
        .ToArray();

    [Fact]
    public void Partial_event_acceptance_preserves_started_runs()
    {
        const string response = """
            {"object":"event","event":"order.paid","contact_id":"con_1","limit_reached":true,
             "runs":[{"object":"automation_run","id":"run_1","automation_id":"au_1","status":"running"}]}
            """;
        var result = JsonSerializer.Deserialize<EventAccepted>(response);
        Assert.NotNull(result);
        Assert.True(result.LimitReached);
        Assert.Equal("run_1", Assert.Single(result.Runs).Id);
    }

    public static TheoryData<string> UpdateRequestNames()
    {
        var data = new TheoryData<string>();
        foreach (var type in UpdateRequests)
        {
            data.Add(type.Name);
        }

        return data;
    }

    [Fact]
    public void There_is_an_update_request_for_every_patch_operation()
    {
        Assert.Equal(
            new[] { "UpdateBroadcastRequest", "UpdateContactRequest", "UpdateDomainRequest", "UpdateEmailRequest", "UpdateSegmentRequest", "UpdateTemplateRequest", "UpdateTopicRequest", "UpdateWebhookRequest" },
            UpdateRequests.Select(t => t.Name));
    }

    /// <summary>
    /// For every property of every update request: unset leaves it out; an explicit empty value ("" / false / 0 /
    /// [] / {}) is sent as such, so it can clear a field; and on fields that accept null, null is sent as null.
    /// </summary>
    [Theory]
    [MemberData(nameof(UpdateRequestNames))]
    public void Update_requests_tell_unset_from_empty_from_null(string typeName)
    {
        var type = UpdateRequests.Single(t => t.Name == typeName);
        JsonAssert.Equal("{}", Wire(Activator.CreateInstance(type)));

        foreach (var property in type.GetProperties().Where(p => p.GetCustomAttribute<JsonPropertyNameAttribute>() is not null))
        {
            var wire = property.GetCustomAttribute<JsonPropertyNameAttribute>()!.Name;
            var (empty, emptyJson) = EmptyValue(property.PropertyType);

            var request = Activator.CreateInstance(type)!;
            property.SetValue(request, empty);
            JsonAssert.Equal($$"""{"{{wire}}":{{emptyJson}}}""", Wire(request));

            if (IsOptional(property.PropertyType))
            {
                var cleared = Activator.CreateInstance(type)!;
                property.SetValue(cleared, Activator.CreateInstance(property.PropertyType, new object?[] { null }));
                JsonAssert.Equal($$"""{"{{wire}}":null}""", Wire(cleared));
            }
            else
            {
                // A plain nullable property set to null is the same as unset.
                var unset = Activator.CreateInstance(type)!;
                property.SetValue(unset, null);
                JsonAssert.Equal("{}", Wire(unset));
            }
        }
    }

    [Fact]
    public void A_template_can_be_made_text_only_and_its_variables_cleared()
    {
        JsonAssert.Equal("""{"html":"","variables":[]}""",
            Wire(new UpdateTemplateRequest { Html = "", Variables = Array.Empty<TemplateVariable>() }));
        JsonAssert.Equal("""{"text":null,"alias":"welcome"}""",
            Wire(new UpdateTemplateRequest { Text = null, Alias = "welcome" }));
    }

    [Fact]
    public void Optional_reads_back_unset_set_and_null()
    {
        Optional<string?> unset = default;
        Optional<string?> cleared = null;
        Optional<string?> set = "x";
        Assert.False(unset.IsSet);
        Assert.True(cleared.IsSet);
        Assert.Null(cleared.Value);
        Assert.Equal("x", set.Value);
        Assert.NotEqual(unset, cleared);
        Assert.Equal(set, new Optional<string?>("x"));
        Assert.Equal("(unset)", unset.ToString());
        Assert.Equal("null", cleared.ToString());

        var back = JsonSerializer.Deserialize<UpdateTopicRequest>("""{"description":null}""", IsentJson.Options)!;
        Assert.True(back.Description.IsSet);
        Assert.Null(back.Description.Value);
        Assert.False(JsonSerializer.Deserialize<UpdateTopicRequest>("{}", IsentJson.Options)!.Description.IsSet);
    }

    [Fact]
    public void Free_form_maps_keep_their_keys_and_values()
    {
        var json = Wire(new SendEventRequest
        {
            Event = "user.signed_up",
            Payload = new Dictionary<string, object?>
            {
                ["camelCase"] = 1,
                ["snake_case"] = "a",
                ["Pascal Case"] = new Dictionary<string, object?> { ["nestedKey"] = true },
                ["nothing"] = null,
                ["html"] = "<b>&</b>",
            },
        });
        JsonAssert.Equal("""{"event":"user.signed_up","payload":{"camelCase":1,"snake_case":"a","Pascal Case":{"nestedKey":true},"nothing":null,"html":"<b>&</b>"}}""", json);
        Assert.Contains("<b>&</b>", json, StringComparison.Ordinal); // not escaped to <

        var contact = JsonSerializer.Deserialize<Contact>("""{"id":"con_1","properties":{"planTier":"pro","seat_count":3}}""", IsentJson.Options)!;
        Assert.Equal("pro", contact.Properties["planTier"].GetString());
        Assert.Equal(3, contact.Properties["seat_count"].GetInt32());
    }

    [Fact]
    public void Recipients_are_always_sent_as_an_array()
    {
        JsonAssert.Equal("""{"to":["a@b.c"]}""", Wire(new SendEmailRequest { To = "a@b.c" }));
        JsonAssert.Equal("""{"to":["a@b.c"]}""", Wire(new SendEmailRequest { To = new[] { "a@b.c" } }));
        JsonAssert.Equal("""{"to":["a@b.c","d@e.f"],"cc":["g@h.i"],"bcc":[],"reply_to":["r@b.c"]}""", Wire(new SendEmailRequest
        {
            To = AddressList.FromAddresses(new[] { "a@b.c", "d@e.f" }),
            Cc = "g@h.i",
            Bcc = new AddressList(),
            ReplyTo = new List<string> { "r@b.c" },
        }));

        // A single string is still read.
        Assert.Equal(new[] { "a@b.c" }, JsonSerializer.Deserialize<AddressList>("\"a@b.c\"", IsentJson.Options)!);
        Assert.Equal(new[] { "a@b.c" }, JsonSerializer.Deserialize<AddressList>("[\"a@b.c\"]", IsentJson.Options)!);
    }

    [Fact]
    public void Responses_read_snake_case_dates_numbers_as_strings_and_ignore_unknown_fields()
    {
        var domain = JsonSerializer.Deserialize<Domain>("""
            {"object":"domain","id":"dom_1","name":"mail.acme.com","status":"verified","region":"eu-west-1","created_at":"2026-12-03T10:00:00.000Z",
             "records":[{"record":"SPF","type":"TXT","name":"send","value":"v=spf1","ttl":"3600","status":"verified","priority":10}],
             "something_new":{"x":1}}
            """, IsentJson.Options)!;
        Assert.Equal("dom_1", domain.Id);
        Assert.Equal(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero), domain.CreatedAt);
        Assert.Equal("send", domain.Records![0].Name);
    }

    [Fact]
    public void Secrets_are_redacted_in_ToString_but_readable()
    {
        var key = JsonSerializer.Deserialize<ApiKeyCreated>("""{"id":"key_1","name":"CI","token":"is_live_supersecret"}""", IsentJson.Options)!;
        Assert.Equal("is_live_supersecret", key.Token);
        Assert.DoesNotContain("supersecret", key.ToString(), StringComparison.Ordinal);
        Assert.Contains("[redacted]", key.ToString(), StringComparison.Ordinal);
        Assert.Contains("key_1", key.ToString(), StringComparison.Ordinal);

        var webhook = JsonSerializer.Deserialize<WebhookWithSecret>("""{"id":"wh_1","signing_secret":"whsec_c2VjcmV0"}""", IsentJson.Options)!;
        Assert.Equal("whsec_c2VjcmV0", webhook.SigningSecret);
        Assert.DoesNotContain("c2VjcmV0", webhook.ToString(), StringComparison.Ordinal);
        Assert.Contains("wh_1", webhook.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Secrets_stay_out_of_every_string_form_but_stay_in_json()
    {
        var key = JsonSerializer.Deserialize<ApiKeyCreated>("""{"id":"key_1","name":"CI","token":"is_live_supersecret"}""", IsentJson.Options)!;
        var webhook = JsonSerializer.Deserialize<WebhookWithSecret>("""{"id":"wh_1","signing_secret":"whsec_c2VjcmV0"}""", IsentJson.Options)!;

        // Interpolation, a base-typed reference, a copy and a collection of them all print through ToString().
        ApiKey asBase = key;
        Webhook webhookAsBase = webhook;
        foreach (var text in new[] { $"{key}", asBase.ToString(), (key with { Name = "copy" }).ToString(), string.Join<ApiKeyCreated>(",", new[] { key }) })
        {
            Assert.DoesNotContain("supersecret", text, StringComparison.Ordinal);
        }

        foreach (var text in new[] { $"{webhook}", webhookAsBase.ToString(), (webhook with { Url = "https://x" }).ToString() })
        {
            Assert.DoesNotContain("c2VjcmV0", text, StringComparison.Ordinal);
        }

        // JSON keeps the real values: callers store them.
        Assert.Contains("is_live_supersecret", JsonSerializer.Serialize(key, IsentJson.Options), StringComparison.Ordinal);
        Assert.Contains("whsec_c2VjcmV0", JsonSerializer.Serialize(webhook, IsentJson.Options), StringComparison.Ordinal);
    }

    [Fact]
    public void The_client_and_its_options_never_print_the_api_key()
    {
        var options = new IsentClientOptions { ApiKey = "is_test_supersecret" };
        using var client = new IsentClient(options);
        Assert.DoesNotContain("supersecret", options.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("supersecret", client.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("supersecret", $"{client.Emails} {client.ApiKeys} {client.Webhooks}", StringComparison.Ordinal);
    }

    [Fact]
    public void Webhook_event_types_are_complete()
    {
        Assert.Equal(17, WebhookEventTypes.All.Count);
        Assert.Equal(WebhookEventTypes.All.Count, WebhookEventTypes.All.Distinct().Count());
    }

    private static string Wire<T>(T value) => System.Text.Encoding.UTF8.GetString(IsentJson.Serialize(value));

    private static bool IsOptional(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>);

    private static (object Value, string Json) EmptyValue(Type type)
    {
        if (IsOptional(type))
        {
            var (inner, json) = EmptyValue(type.GetGenericArguments()[0]);
            return (Activator.CreateInstance(type, inner)!, json);
        }

        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string))
        {
            return ("", "\"\"");
        }

        if (type == typeof(bool))
        {
            return (false, "false");
        }

        if (type == typeof(int))
        {
            return (0, "0");
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
        {
            return (Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GetGenericArguments()))!, "{}");
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            return (Array.CreateInstance(type.GetGenericArguments()[0], 0), "[]");
        }

        throw new NotSupportedException($"No empty value for {type}; add one to the test.");
    }
}
