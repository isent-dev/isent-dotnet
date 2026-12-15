using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Isent.Tests;

/// <summary>One API operation: how to call it and what must go over the wire.</summary>
internal sealed record Operation(
    string OperationId,
    string Method,
    string PathAndQuery,
    string? Body,
    Func<IsentClient, Task> Invoke,
    bool Idempotent = false,
    string Accept = "application/json")
{
    public override string ToString() => OperationId;
}

/// <summary>Every operation of the spec, called with typical arguments.</summary>
internal static class Operations
{
    public static readonly IReadOnlyList<Operation> All = new Operation[]
    {
        // Emails
        new("emails.send", "POST", "/v1/emails",
            """{"from":"Acme <hello@mail.acme.com>","to":["amira@example.com"],"cc":["a@example.com","b@example.com"],"subject":"Welcome","html":"<p>Hi</p>","tags":[{"name":"category","value":"welcome"}],"headers":{"X-Entity-Ref-ID":"42"},"scheduled_at":"in 1 hour"}""",
            c => c.Emails.SendAsync(new SendEmailRequest
            {
                From = "Acme <hello@mail.acme.com>",
                To = "amira@example.com",
                Cc = new[] { "a@example.com", "b@example.com" },
                Subject = "Welcome",
                Html = "<p>Hi</p>",
                Tags = new[] { new EmailTag("category", "welcome") },
                Headers = new Dictionary<string, string> { ["X-Entity-Ref-ID"] = "42" },
                ScheduledAt = "in 1 hour",
            }), Idempotent: true),
        new("emails.batch", "POST", "/v1/emails/batch",
            """[{"to":["amira@example.com"],"template":{"id":"welcome","variables":{"first_name":"Amira","orderTotal":12}}},{"from":"a@acme.com","to":["zoe@example.com"],"subject":"Hi","text":"Hi"}]""",
            c => c.Emails.BatchAsync(new[]
            {
                new BatchEmailRequest
                {
                    To = "amira@example.com",
                    Template = new EmailTemplate { Id = "welcome", Variables = new Dictionary<string, object?> { ["first_name"] = "Amira", ["orderTotal"] = 12 } },
                },
                new BatchEmailRequest { From = "a@acme.com", To = new List<string> { "zoe@example.com" }, Subject = "Hi", Text = "Hi" },
            }), Idempotent: true),
        new("emails.list", "GET", "/v1/emails?limit=10&after=em_9", null,
            c => c.Emails.ListAsync(new ListEmailsRequest { Limit = 10, After = "em_9" })),
        new("emails.get", "GET", "/v1/emails/em_1", null, c => c.Emails.GetAsync("em_1")),
        new("emails.update", "PATCH", "/v1/emails/em_1", """{"scheduled_at":"2030-01-01T09:00:00Z"}""",
            c => c.Emails.UpdateAsync("em_1", new UpdateEmailRequest { ScheduledAt = "2030-01-01T09:00:00Z" })),
        new("emails.cancel", "POST", "/v1/emails/em_1/cancel", null, c => c.Emails.CancelAsync("em_1")),

        new("emails.simulate", "POST", "/v1/sandbox/emails",
            """{"from":"mail@example.com","to":["zoe@example.com"],"subject":"Hello {{name}}","text":"Hi","html":"<p>Hi</p>","event":"email.delivered","variables":{"name":"Zoe"}}""",
            c => c.Emails.SimulateAsync(new SimulateEmailRequest
            {
                From = "mail@example.com", To = "zoe@example.com", Subject = "Hello {{name}}", Text = "Hi", Html = "<p>Hi</p>",
                Event = "email.delivered", Variables = new Dictionary<string, string> { ["name"] = "Zoe" },
            })),

        // Received emails
        new("receivedEmails.list", "GET", "/v1/received-emails?recipient=zoe%2Ba%40example.com&query=order%20%231&domain_id=dom_1&limit=2&after=em_9", null,
            c => c.ReceivedEmails.ListAsync(new ListReceivedEmailsRequest
            {
                Recipient = "zoe+a@example.com", Query = "order #1", DomainId = "dom_1", Limit = 2, After = "em_9",
            })),
        new("receivedEmails.get", "GET", "/v1/received-emails/em_1", null, c => c.ReceivedEmails.GetAsync("em_1")),
        new("receivedEmails.attachments.download", "GET", "/v1/received-emails/em_1/attachments/att_1", null,
            c => c.ReceivedEmails.Attachments.DownloadAsync("em_1", "att_1"), Accept: "application/octet-stream"),

        // Domains
        new("domains.list", "GET", "/v1/domains", null, c => c.Domains.ListAsync()),
        new("domains.create", "POST", "/v1/domains",
            """{"name":"mail.acme.com","region":"eu-west-1","return_path":"send","open_tracking":true,"click_tracking":false,"tls":"opportunistic","tracking_subdomain":"links","receiving":true}""",
            c => c.Domains.CreateAsync(new CreateDomainRequest
            {
                Name = "mail.acme.com", Region = "eu-west-1", ReturnPath = "send", OpenTracking = true, ClickTracking = false,
                Tls = "opportunistic", TrackingSubdomain = "links", Receiving = true,
            })),
        new("domains.get", "GET", "/v1/domains/dom_1", null, c => c.Domains.GetAsync("dom_1")),
        new("domains.update", "PATCH", "/v1/domains/dom_1",
            """{"open_tracking":false,"click_tracking":true,"tls":"enforced","tracking_subdomain":null,"sending":true,"receiving":false,"ip_pool":"shared","dedicated_ip_id":null}""",
            c => c.Domains.UpdateAsync("dom_1", new UpdateDomainRequest
            {
                OpenTracking = false, ClickTracking = true, Tls = "enforced", TrackingSubdomain = null, Sending = true, Receiving = false,
                IpPool = "shared", DedicatedIpId = null,
            })),
        new("domains.delete", "DELETE", "/v1/domains/dom_1", null, c => c.Domains.DeleteAsync("dom_1")),
        new("domains.verify", "POST", "/v1/domains/dom_1/verify", null, c => c.Domains.VerifyAsync("dom_1")),

        // API keys
        new("apiKeys.list", "GET", "/v1/api-keys", null, c => c.ApiKeys.ListAsync()),
        new("apiKeys.create", "POST", "/v1/api-keys", """{"name":"CI","permission":"sending_access","domain_id":"dom_1","mode":"test"}""",
            c => c.ApiKeys.CreateAsync(new CreateApiKeyRequest { Name = "CI", Permission = "sending_access", DomainId = "dom_1", Mode = "test" })),
        new("apiKeys.delete", "DELETE", "/v1/api-keys/key_1", null, c => c.ApiKeys.DeleteAsync("key_1")),

        // Contacts
        new("contacts.list", "GET", "/v1/contacts?search=amira&segment_id=seg_1&limit=5", null,
            c => c.Contacts.ListAsync(new ListContactsRequest { Search = "amira", SegmentId = "seg_1", Limit = 5 })),
        new("contacts.create", "POST", "/v1/contacts",
            """{"email":"amira@example.com","first_name":"Amira","last_name":"Haddad","unsubscribed":false,"properties":{"plan_tier":"pro","signupSource":"ads","seats":3,"vip":true,"note":null},"topics":[{"id":"top_1","subscribed":true}],"segment_ids":["seg_1"]}""",
            c => c.Contacts.CreateAsync(new CreateContactRequest
            {
                Email = "amira@example.com", FirstName = "Amira", LastName = "Haddad", Unsubscribed = false,
                Properties = new Dictionary<string, object?> { ["plan_tier"] = "pro", ["signupSource"] = "ads", ["seats"] = 3, ["vip"] = true, ["note"] = null },
                Topics = new[] { new TopicSubscription("top_1", true) },
                SegmentIds = new[] { "seg_1" },
            })),
        new("contacts.get", "GET", "/v1/contacts/amira+news@example.com", null, c => c.Contacts.GetAsync("amira+news@example.com")),
        new("contacts.update", "PATCH", "/v1/contacts/con_1",
            """{"first_name":"Amira","last_name":null,"unsubscribed":true,"properties":{"plan":"team"},"topics":[]}""",
            c => c.Contacts.UpdateAsync("con_1", new UpdateContactRequest
            {
                FirstName = "Amira", LastName = null, Unsubscribed = true,
                Properties = new Dictionary<string, object?> { ["plan"] = "team" }, Topics = Array.Empty<TopicSubscription>(),
            })),
        new("contacts.delete", "DELETE", "/v1/contacts/con_1", null, c => c.Contacts.DeleteAsync("con_1")),
        new("contacts.topics.list", "GET", "/v1/contacts/con_1/topics", null, c => c.Contacts.Topics.ListAsync("con_1")),
        new("contacts.topics.update", "PATCH", "/v1/contacts/con_1/topics", """[{"id":"top_1","subscribed":false}]""",
            c => c.Contacts.Topics.UpdateAsync("con_1", new[] { new TopicSubscription("top_1", false) })),

        // Segments
        new("segments.list", "GET", "/v1/segments", null, c => c.Segments.ListAsync()),
        new("segments.create", "POST", "/v1/segments", """{"name":"VIP","filter":{"plan":{"equals":"pro"}}}""",
            c => c.Segments.CreateAsync(new CreateSegmentRequest
            {
                Name = "VIP",
                Filter = new Dictionary<string, object?> { ["plan"] = new Dictionary<string, object?> { ["equals"] = "pro" } },
            })),
        new("segments.get", "GET", "/v1/segments/seg_1", null, c => c.Segments.GetAsync("seg_1")),
        new("segments.update", "PATCH", "/v1/segments/seg_1", """{"name":"VIPs","filter":null}""",
            c => c.Segments.UpdateAsync("seg_1", new UpdateSegmentRequest { Name = "VIPs", Filter = null })),
        new("segments.delete", "DELETE", "/v1/segments/seg_1", null, c => c.Segments.DeleteAsync("seg_1")),
        new("segments.contacts.add", "POST", "/v1/segments/seg_1/contacts", """{"contact_ids":["con_1"],"emails":["zoe@example.com"]}""",
            c => c.Segments.Contacts.AddAsync("seg_1", new AddSegmentContactsRequest { ContactIds = new[] { "con_1" }, Emails = new[] { "zoe@example.com" } })),
        new("segments.contacts.remove", "DELETE", "/v1/segments/seg_1/contacts/con_1", null, c => c.Segments.Contacts.RemoveAsync("seg_1", "con_1")),

        // Topics
        new("topics.list", "GET", "/v1/topics", null, c => c.Topics.ListAsync()),
        new("topics.create", "POST", "/v1/topics", """{"name":"Product news","description":"Monthly","default_subscription":"opt_out","visibility":"public"}""",
            c => c.Topics.CreateAsync(new CreateTopicRequest { Name = "Product news", Description = "Monthly", DefaultSubscription = "opt_out", Visibility = "public" })),
        new("topics.get", "GET", "/v1/topics/top_1", null, c => c.Topics.GetAsync("top_1")),
        new("topics.update", "PATCH", "/v1/topics/top_1", """{"name":"News","description":null,"default_subscription":"opt_in","visibility":"private"}""",
            c => c.Topics.UpdateAsync("top_1", new UpdateTopicRequest { Name = "News", Description = null, DefaultSubscription = "opt_in", Visibility = "private" })),
        new("topics.delete", "DELETE", "/v1/topics/top_1", null, c => c.Topics.DeleteAsync("top_1")),

        // Broadcasts
        new("broadcasts.list", "GET", "/v1/broadcasts?limit=2", null, c => c.Broadcasts.ListAsync(new ListBroadcastsRequest { Limit = 2 })),
        new("broadcasts.create", "POST", "/v1/broadcasts",
            """{"name":"Launch","segment_id":"seg_1","topic_id":"top_1","template_id":"tmpl_1","from":"a@acme.com","reply_to":"r@acme.com","subject":"We launched","preview_text":"Big news","html":"<p>Hi {{first_name}}</p>","text":"Hi"}""",
            c => c.Broadcasts.CreateAsync(new CreateBroadcastRequest
            {
                Name = "Launch", SegmentId = "seg_1", TopicId = "top_1", TemplateId = "tmpl_1", From = "a@acme.com", ReplyTo = "r@acme.com",
                Subject = "We launched", PreviewText = "Big news", Html = "<p>Hi {{first_name}}</p>", Text = "Hi",
            })),
        new("broadcasts.get", "GET", "/v1/broadcasts/bc_1", null, c => c.Broadcasts.GetAsync("bc_1")),
        new("broadcasts.update", "PATCH", "/v1/broadcasts/bc_1",
            """{"name":"L","segment_id":null,"topic_id":null,"template_id":"tmpl_2","from":null,"reply_to":null,"subject":"S","preview_text":"","html":null,"text":""}""",
            c => c.Broadcasts.UpdateAsync("bc_1", new UpdateBroadcastRequest
            {
                Name = "L", SegmentId = null, TopicId = null, TemplateId = "tmpl_2", From = null, ReplyTo = null, Subject = "S",
                PreviewText = "", Html = null, Text = "",
            })),
        new("broadcasts.delete", "DELETE", "/v1/broadcasts/bc_1", null, c => c.Broadcasts.DeleteAsync("bc_1")),
        new("broadcasts.cancel", "POST", "/v1/broadcasts/bc_1/cancel", null, c => c.Broadcasts.CancelAsync("bc_1")),
        new("broadcasts.send", "POST", "/v1/broadcasts/bc_1/send", """{"scheduled_at":"in 1 hour"}""",
            c => c.Broadcasts.SendAsync("bc_1", new SendBroadcastRequest { ScheduledAt = "in 1 hour" })),

        // Templates
        new("templates.list", "GET", "/v1/templates", null, c => c.Templates.ListAsync()),
        new("templates.create", "POST", "/v1/templates",
            """{"name":"Welcome","alias":"welcome","subject":"Hi {{first_name}}","from":"a@acme.com","reply_to":"r@acme.com","html":"<p>Hi</p>","text":"Hi","variables":[{"key":"first_name","type":"string","fallback":"there"}]}""",
            c => c.Templates.CreateAsync(new CreateTemplateRequest
            {
                Name = "Welcome", Alias = "welcome", Subject = "Hi {{first_name}}", From = "a@acme.com", ReplyTo = "r@acme.com", Html = "<p>Hi</p>", Text = "Hi",
                Variables = new[] { new TemplateVariable { Key = "first_name", Type = "string", Fallback = "there" } },
            })),
        new("templates.get", "GET", "/v1/templates/welcome", null, c => c.Templates.GetAsync("welcome")),
        new("templates.update", "PATCH", "/v1/templates/welcome",
            """{"name":"W","alias":null,"subject":"S","from":null,"reply_to":null,"html":"","text":"Hi","variables":[]}""",
            c => c.Templates.UpdateAsync("welcome", new UpdateTemplateRequest
            {
                Name = "W", Alias = null, Subject = "S", From = null, ReplyTo = null, Html = "", Text = "Hi", Variables = Array.Empty<TemplateVariable>(),
            })),
        new("templates.delete", "DELETE", "/v1/templates/welcome", null, c => c.Templates.DeleteAsync("welcome")),
        new("templates.publish", "POST", "/v1/templates/welcome/publish", null, c => c.Templates.PublishAsync("welcome")),

        // Events
        new("events.send", "POST", "/v1/events", """{"event":"order.paid","email":"amira@example.com","contact_id":"con_1","payload":{"order_id":"o_1","lineItems":[{"sku_code":"a"}]}}""",
            c => c.Events.SendAsync(new SendEventRequest
            {
                Event = "order.paid", Email = "amira@example.com", ContactId = "con_1",
                Payload = new Dictionary<string, object?> { ["order_id"] = "o_1", ["lineItems"] = new[] { new Dictionary<string, object?> { ["sku_code"] = "a" } } },
            }), Idempotent: true),

        // Webhooks
        new("webhooks.list", "GET", "/v1/webhooks", null, c => c.Webhooks.ListAsync()),
        new("webhooks.create", "POST", "/v1/webhooks", """{"url":"https://acme.com/hooks","events":["email.delivered","email.bounced"],"description":"Prod"}""",
            c => c.Webhooks.CreateAsync(new CreateWebhookRequest
            {
                Url = "https://acme.com/hooks", Events = new[] { WebhookEventTypes.EmailDelivered, WebhookEventTypes.EmailBounced }, Description = "Prod",
            })),
        new("webhooks.get", "GET", "/v1/webhooks/wh_1", null, c => c.Webhooks.GetAsync("wh_1")),
        new("webhooks.update", "PATCH", "/v1/webhooks/wh_1", """{"url":"https://acme.com/h2","events":[],"description":null,"status":"disabled"}""",
            c => c.Webhooks.UpdateAsync("wh_1", new UpdateWebhookRequest { Url = "https://acme.com/h2", Events = Array.Empty<string>(), Description = null, Status = "disabled" })),
        new("webhooks.delete", "DELETE", "/v1/webhooks/wh_1", null, c => c.Webhooks.DeleteAsync("wh_1")),
        new("webhooks.rotateSecret", "POST", "/v1/webhooks/wh_1/rotate-secret", null, c => c.Webhooks.RotateSecretAsync("wh_1")),
        new("webhooks.deliveries.list", "GET", "/v1/webhooks/wh_1/deliveries?limit=5&after=whd_1", null,
            c => c.Webhooks.Deliveries.ListAsync("wh_1", new ListWebhookDeliveriesRequest { Limit = 5, After = "whd_1" })),
        new("webhooks.deliveries.replay", "POST", "/v1/webhooks/wh_1/deliveries/whd_1/replay", null, c => c.Webhooks.Deliveries.ReplayAsync("wh_1", "whd_1")),
        new("webhooks.test", "POST", "/v1/webhooks/wh_1/test", """{"event":"email.sent"}""",
            c => c.Webhooks.TestAsync("wh_1", new TestWebhookRequest { Event = WebhookEventTypes.EmailSent })),

        // Suppressions
        new("suppressions.list", "GET", "/v1/suppressions?reason=bounce&search=example.com&limit=20", null,
            c => c.Suppressions.ListAsync(new ListSuppressionsRequest { Reason = "bounce", Search = "example.com", Limit = 20 })),
        new("suppressions.create", "POST", "/v1/suppressions", """{"email":"zoe@example.com","detail":"Asked by phone"}""",
            c => c.Suppressions.CreateAsync(new CreateSuppressionRequest { Email = "zoe@example.com", Detail = "Asked by phone" })),
        new("suppressions.delete", "DELETE", "/v1/suppressions/zoe@example.com", null, c => c.Suppressions.DeleteAsync("zoe@example.com")),
    };

    public static TheoryData<string> Ids()
    {
        var data = new TheoryData<string>();
        foreach (var op in All)
        {
            data.Add(op.OperationId);
        }

        return data;
    }

    public static Operation Get(string id) => All.Single(op => op.OperationId == id);
}
