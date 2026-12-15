using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Isent.Tests;

/// <summary>
/// The SDK against the contract (openapi/isent.openapi.json): every operation has a method with the right HTTP method,
/// path, idempotency and pagination, every schema property has a model property, and every error name and webhook
/// event type is known. When the spec gains something the SDK lacks, these fail.
/// </summary>
public class SpecCoverageTests
{
    private static readonly JsonDocument Spec = Repo.Spec();

    private static IEnumerable<(string Path, string Method, JsonElement Op)> SpecOperations() =>
        from path in Spec.RootElement.GetProperty("paths").EnumerateObject()
        from method in path.Value.EnumerateObject()
        where method.Name is "get" or "post" or "patch" or "put" or "delete"
        select (path.Name, method.Name.ToUpperInvariant(), method.Value);

    /// <summary>The method an operation id maps to: <c>contacts.topics.update</c> is <c>Contacts.Topics.UpdateAsync</c>.</summary>
    internal static (object Resource, MethodInfo[] Methods) Resolve(IsentClient client, string operationId)
    {
        var parts = operationId.Split('.');
        object target = client;
        foreach (var part in parts[..^1])
        {
            var property = target.GetType().GetProperty(Pascal(part)) ?? throw new MissingMemberException(target.GetType().Name, Pascal(part));
            target = property.GetValue(target)!;
        }

        var name = Pascal(parts[^1]) + "Async";
        var methods = target.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance).Where(m => m.Name == name).ToArray();
        return (target, methods);
    }

    private static string Pascal(string camel) => char.ToUpperInvariant(camel[0]) + camel[1..];

    [Fact]
    public void Every_operation_has_a_method_and_every_method_an_operation()
    {
        using var client = new IsentClient(new System.Net.Http.HttpClient(), new IsentClientOptions { ApiKey = "is_test_x" });
        var ids = SpecOperations().Select(o => o.Op.GetProperty("operationId").GetString()!).ToList();
        Assert.Equal(64, ids.Count);
        foreach (var id in ids)
        {
            var (_, methods) = Resolve(client, id);
            Assert.True(methods.Length == 2, $"{id}: expected two overloads (with and without RequestOptions), found {methods.Length}");
        }

        // The other way round: every public *Async method of a resource (but ListAllAsync) is an operation.
        var expected = ids.ToHashSet();
        var resources = new List<(string Prefix, object Resource)>();
        void Walk(string prefix, object resource)
        {
            resources.Add((prefix, resource));
            foreach (var p in resource.GetType().GetProperties().Where(p => p.PropertyType.Name.EndsWith("Resource", StringComparison.Ordinal)))
            {
                Walk(prefix + "." + char.ToLowerInvariant(p.Name[0]) + p.Name[1..], p.GetValue(resource)!);
            }
        }

        foreach (var p in typeof(IsentClient).GetProperties().Where(p => p.PropertyType.Name.EndsWith("Resource", StringComparison.Ordinal)))
        {
            Walk(char.ToLowerInvariant(p.Name[0]) + p.Name[1..], p.GetValue(client)!);
        }

        foreach (var (prefix, resource) in resources)
        {
            foreach (var method in resource.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                         .Where(m => m.Name.EndsWith("Async", StringComparison.Ordinal) && m.Name != "ListAllAsync"))
            {
                var op = prefix + "." + char.ToLowerInvariant(method.Name[0]) + method.Name[1..^"Async".Length];
                Assert.True(expected.Contains(op), $"{resource.GetType().Name}.{method.Name} has no operation {op} in the spec");
            }
        }
    }

    [Fact]
    public void The_operation_table_covers_the_spec_with_its_methods_and_paths()
    {
        var ops = SpecOperations().ToList();
        Assert.Equal(ops.Select(o => o.Op.GetProperty("operationId").GetString()).OrderBy(x => x), Operations.All.Select(o => o.OperationId).OrderBy(x => x));
        foreach (var (path, method, op) in ops)
        {
            var mine = Operations.Get(op.GetProperty("operationId").GetString()!);
            Assert.Equal(method, mine.Method);
            var pattern = "^/v1" + Regex.Replace(path, @"\{[^}]+\}", "[^/]+") + @"(\?.*)?$";
            Assert.Matches(pattern, mine.PathAndQuery);
        }
    }

    [Fact]
    public void Exactly_the_operations_that_take_an_idempotency_key_get_one()
    {
        var takesKey = SpecOperations()
            .Where(o => o.Op.TryGetProperty("parameters", out var ps) && ps.EnumerateArray().Any(p => p.GetProperty("in").GetString() == "header" && p.GetProperty("name").GetString() == "Idempotency-Key"))
            .Select(o => o.Op.GetProperty("operationId").GetString())
            .OrderBy(x => x);
        Assert.Equal(new[] { "emails.batch", "emails.send", "events.send" }, takesKey);
        Assert.Equal(takesKey, Operations.All.Where(o => o.Idempotent).Select(o => o.OperationId).OrderBy(x => x));
    }

    [Fact]
    public void ListAllAsync_exists_exactly_on_the_paginated_operations()
    {
        using var client = new IsentClient(new System.Net.Http.HttpClient(), new IsentClientOptions { ApiKey = "is_test_x" });
        foreach (var (_, _, op) in SpecOperations())
        {
            var id = op.GetProperty("operationId").GetString()!;
            var (resource, _) = Resolve(client, id);
            var hasListAll = resource.GetType().GetMethod("ListAllAsync", Type.EmptyTypes) is not null
                             || resource.GetType().GetMethods().Any(m => m.Name == "ListAllAsync");
            var paginated = op.TryGetProperty("x-isent-pagination", out _);
            if (id.EndsWith(".list", StringComparison.Ordinal))
            {
                Assert.True(paginated == hasListAll, $"{id}: paginated {paginated}, ListAllAsync {hasListAll}");
            }
            else
            {
                Assert.False(paginated, id);
            }
        }
    }

    [Fact]
    public void Knows_every_error_name_of_the_ApiError_enum()
    {
        var names = Spec.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("ApiError")
            .GetProperty("properties").GetProperty("name").GetProperty("enum").EnumerateArray().Select(e => e.GetString()!);
        var known = typeof(IsentErrorNames).GetFields().Select(f => (string)f.GetRawConstantValue()!).ToHashSet();
        foreach (var name in names)
        {
            Assert.Contains(name, known);
        }
    }

    [Fact]
    public void Knows_every_webhook_event_type()
    {
        var types = Spec.RootElement.GetProperty("webhooks").EnumerateObject().Select(w => w.Name).OrderBy(x => x).ToList();
        Assert.Equal(17, types.Count);
        Assert.Equal(types, WebhookEventTypes.All.OrderBy(x => x));
        Assert.Equal(types, WebhookVerifier.KnownEventTypes.Keys.OrderBy(x => x));
    }

    // Every component schema and the C# type it maps to. A new schema in the spec fails until it is mapped here.
    private static readonly Dictionary<string, Type?> SchemaTypes = new()
    {
        ["ApiError"] = null, // errors are IsentException; its names are checked above
        ["WebhookEvent"] = null, // the union; its members are checked one by one
        ["ApiKey"] = typeof(ApiKey),
        ["ApiKeyCreated"] = typeof(ApiKeyCreated),
        ["ApiKeyList"] = typeof(IsentList<ApiKey>),
        ["AttachmentDownload"] = typeof(AttachmentDownload),
        ["AutomationRun"] = typeof(AutomationRun),
        ["Broadcast"] = typeof(Broadcast),
        ["BroadcastList"] = typeof(IsentList<Broadcast>),
        ["Contact"] = typeof(Contact),
        ["ContactList"] = typeof(IsentList<Contact>),
        ["ContactTopic"] = typeof(ContactTopic),
        ["ContactTopicList"] = typeof(IsentList<ContactTopic>),
        ["DeletedObject"] = typeof(DeletedObject),
        ["DeletedSuppression"] = typeof(DeletedSuppression),
        ["DnsRecord"] = typeof(DnsRecord),
        ["Domain"] = typeof(Domain),
        ["DomainList"] = typeof(IsentList<Domain>),
        ["Email"] = typeof(Email),
        ["EmailAttachment"] = typeof(EmailAttachment),
        ["EmailDetail"] = typeof(EmailDetail),
        ["EmailEvent"] = typeof(EmailEvent),
        ["EmailList"] = typeof(IsentList<Email>),
        ["EmailTag"] = typeof(EmailTag),
        ["EventAccepted"] = typeof(EventAccepted),
        ["ReceivedEmail"] = typeof(ReceivedEmail),
        ["ReceivedEmailAttachment"] = typeof(ReceivedEmailAttachment),
        ["ReceivedEmailDetail"] = typeof(ReceivedEmailDetail),
        ["ReceivedEmailList"] = typeof(IsentList<ReceivedEmail>),
        ["SandboxEmail"] = typeof(SandboxEmail),
        ["Segment"] = typeof(Segment),
        ["SegmentContactRemoved"] = typeof(SegmentContactRemoved),
        ["SegmentContactsAdded"] = typeof(SegmentContactsAdded),
        ["SegmentList"] = typeof(IsentList<Segment>),
        ["SendBatchResponse"] = typeof(SendBatchResponse),
        ["SendEmailRequest"] = typeof(SendEmailRequest),
        ["SendEmailResponse"] = typeof(SendEmailResponse),
        ["Suppression"] = typeof(Suppression),
        ["SuppressionList"] = typeof(IsentList<Suppression>),
        ["Template"] = typeof(Template),
        ["TemplateList"] = typeof(IsentList<Template>),
        ["TemplateVariable"] = typeof(TemplateVariable),
        ["Topic"] = typeof(Topic),
        ["TopicList"] = typeof(IsentList<Topic>),
        ["Webhook"] = typeof(Webhook),
        ["WebhookDelivery"] = typeof(WebhookDelivery),
        ["WebhookDeliveryList"] = typeof(IsentList<WebhookDelivery>),
        ["WebhookList"] = typeof(IsentList<Webhook>),
        ["WebhookWithSecret"] = typeof(WebhookWithSecret),
        ["EmailSentEvent"] = typeof(EmailSentEvent),
        ["EmailDeliveredEvent"] = typeof(EmailDeliveredEvent),
        ["EmailDeliveryDelayedEvent"] = typeof(EmailDeliveryDelayedEvent),
        ["EmailBouncedEvent"] = typeof(EmailBouncedEvent),
        ["EmailComplainedEvent"] = typeof(EmailComplainedEvent),
        ["EmailOpenedEvent"] = typeof(EmailOpenedEvent),
        ["EmailClickedEvent"] = typeof(EmailClickedEvent),
        ["EmailSuppressedEvent"] = typeof(EmailSuppressedEvent),
        ["EmailReceivedEvent"] = typeof(EmailReceivedEvent),
        ["EmailScheduledEvent"] = typeof(EmailScheduledEvent),
        ["EmailFailedEvent"] = typeof(EmailFailedEvent),
        ["DomainCreatedEvent"] = typeof(DomainCreatedEvent),
        ["DomainUpdatedEvent"] = typeof(DomainUpdatedEvent),
        ["DomainDeletedEvent"] = typeof(DomainDeletedEvent),
        ["ContactCreatedEvent"] = typeof(ContactCreatedEvent),
        ["ContactUpdatedEvent"] = typeof(ContactUpdatedEvent),
        ["ContactDeletedEvent"] = typeof(ContactDeletedEvent),
    };

    // The request type of each operation's inline body or query.
    private static readonly Dictionary<string, Type> RequestTypes = new()
    {
        ["apiKeys.create"] = typeof(CreateApiKeyRequest),
        ["broadcasts.list"] = typeof(ListBroadcastsRequest),
        ["broadcasts.create"] = typeof(CreateBroadcastRequest),
        ["broadcasts.update"] = typeof(UpdateBroadcastRequest),
        ["broadcasts.send"] = typeof(SendBroadcastRequest),
        ["contacts.list"] = typeof(ListContactsRequest),
        ["contacts.create"] = typeof(CreateContactRequest),
        ["contacts.update"] = typeof(UpdateContactRequest),
        ["contacts.topics.update"] = typeof(TopicSubscription),
        ["domains.create"] = typeof(CreateDomainRequest),
        ["domains.update"] = typeof(UpdateDomainRequest),
        ["emails.list"] = typeof(ListEmailsRequest),
        ["emails.send"] = typeof(SendEmailRequest),
        ["emails.simulate"] = typeof(SimulateEmailRequest),
        ["receivedEmails.list"] = typeof(ListReceivedEmailsRequest),
        ["emails.batch"] = typeof(BatchEmailRequest),
        ["emails.update"] = typeof(UpdateEmailRequest),
        ["events.send"] = typeof(SendEventRequest),
        ["segments.create"] = typeof(CreateSegmentRequest),
        ["segments.update"] = typeof(UpdateSegmentRequest),
        ["segments.contacts.add"] = typeof(AddSegmentContactsRequest),
        ["suppressions.list"] = typeof(ListSuppressionsRequest),
        ["suppressions.create"] = typeof(CreateSuppressionRequest),
        ["templates.create"] = typeof(CreateTemplateRequest),
        ["templates.update"] = typeof(UpdateTemplateRequest),
        ["topics.create"] = typeof(CreateTopicRequest),
        ["topics.update"] = typeof(UpdateTopicRequest),
        ["webhooks.create"] = typeof(CreateWebhookRequest),
        ["webhooks.update"] = typeof(UpdateWebhookRequest),
        ["webhooks.test"] = typeof(TestWebhookRequest),
        ["webhooks.deliveries.list"] = typeof(ListWebhookDeliveriesRequest),
    };

    [Fact]
    public void Every_schema_is_mapped_to_a_type()
    {
        var schemas = Spec.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject().Select(s => s.Name).OrderBy(x => x);
        Assert.Equal(schemas, SchemaTypes.Keys.OrderBy(x => x));
    }

    [Fact]
    public void Every_schema_property_has_a_model_property()
    {
        var missing = new List<string>();
        foreach (var schema in Spec.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject())
        {
            if (SchemaTypes[schema.Name] is { } type)
            {
                CheckSchema(schema.Value, type, schema.Name, missing);
            }
        }

        Assert.Empty(missing);
    }

    [Fact]
    public void Every_request_body_and_query_parameter_has_a_request_property()
    {
        var missing = new List<string>();
        var covered = new HashSet<string>();
        foreach (var (_, _, op) in SpecOperations())
        {
            var id = op.GetProperty("operationId").GetString()!;
            if (op.TryGetProperty("requestBody", out var body))
            {
                var schema = body.GetProperty("content").GetProperty("application/json").GetProperty("schema");
                Assert.True(RequestTypes.TryGetValue(id, out var type), $"{id}: no request type for its body");
                CheckSchema(schema, type!, id, missing);
                covered.Add(id);
            }

            if (op.TryGetProperty("parameters", out var parameters))
            {
                foreach (var p in parameters.EnumerateArray().Where(p => p.TryGetProperty("in", out var i) && i.GetString() == "query"))
                {
                    Assert.True(RequestTypes.TryGetValue(id, out var type), $"{id}: no request type for its query");
                    var name = p.GetProperty("name").GetString()!;
                    if (FindProperty(type!, name) is null)
                    {
                        missing.Add($"{id}: query parameter {name} ({type!.Name})");
                    }

                    covered.Add(id);
                }
            }
        }

        // A batch carries no attachments and no scheduling (its description says so), though its items share the
        // SendEmailRequest schema: BatchEmailRequest leaves both out, and nothing else may be missing.
        var batch = SpecOperations().Single(o => o.Op.GetProperty("operationId").GetString() == "emails.batch").Op;
        Assert.Contains("No attachments or scheduling.", batch.GetProperty("description").GetString(), StringComparison.Ordinal);
        var notInBatch = new[] { "emails.batch[].attachments (BatchEmailRequest)", "emails.batch[].scheduled_at (BatchEmailRequest)" };
        Assert.Equal(notInBatch, missing.Where(m => m.StartsWith("emails.batch[]", StringComparison.Ordinal)).OrderBy(m => m, StringComparer.Ordinal));
        Assert.Empty(missing.Except(notInBatch));
        Assert.Equal(covered.OrderBy(x => x), RequestTypes.Keys.OrderBy(x => x));
    }

    // Enum-valued properties are strings, so a value this version does not know still reads (forward compatible).
    // Each property's documentation lists its values instead: a value the spec gains fails here until it is documented.
    [Fact]
    public void Every_enum_value_is_listed_on_its_property()
    {
        var docs = System.Xml.Linq.XDocument.Load(System.IO.Path.ChangeExtension(typeof(IsentClient).Assembly.Location, ".xml"));
        var summaries = docs.Descendants("member").ToDictionary(m => m.Attribute("name")!.Value, m => m.Element("summary")?.ToString() ?? "");
        var missing = new List<string>();
        var checkedProperties = 0;

        void Check(PropertyInfo property, JsonElement schema, string where)
        {
            schema = Deref(schema);
            if (schema.TryGetProperty("items", out var items))
            {
                schema = Deref(items);
            }

            if (!schema.TryGetProperty("enum", out var values))
            {
                return;
            }

            checkedProperties++;
            var key = $"P:{property.DeclaringType!.FullName}.{property.Name}";
            summaries.TryGetValue(key, out var summary);
            foreach (var value in values.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!))
            {
                if (summary is null || !summary.Contains($"<c>{value}</c>", StringComparison.Ordinal))
                {
                    missing.Add($"{where}: {value} ({key})");
                }
            }
        }

        void Walk(JsonElement schema, Type type, string where)
        {
            schema = Deref(schema);
            if (schema.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "array")
            {
                Walk(schema.GetProperty("items"), ElementType(type) ?? type, where + "[]");
                return;
            }

            foreach (var variant in new[] { "anyOf", "oneOf" })
            {
                if (schema.TryGetProperty(variant, out var options) && !schema.TryGetProperty("properties", out _))
                {
                    foreach (var option in options.EnumerateArray())
                    {
                        Walk(option, type, where);
                    }

                    return;
                }
            }

            if (!schema.TryGetProperty("properties", out var properties) || type == typeof(Attachment))
            {
                return;
            }

            foreach (var property in properties.EnumerateObject())
            {
                if (FindProperty(type, property.Name) is not { } clr)
                {
                    continue; // reported by the property tests above
                }

                var propertyType = Unwrap(clr.PropertyType);
                Check(clr, property.Value, where + "." + property.Name);
                if (!IsMap(propertyType))
                {
                    Walk(property.Value, ElementType(propertyType) ?? propertyType, where + "." + property.Name);
                }
            }
        }

        foreach (var schema in Spec.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject())
        {
            if (SchemaTypes[schema.Name] is { } type)
            {
                Walk(schema.Value, type, schema.Name);
            }
        }

        foreach (var (_, _, op) in SpecOperations())
        {
            var id = op.GetProperty("operationId").GetString()!;
            if (op.TryGetProperty("requestBody", out var body))
            {
                Walk(body.GetProperty("content").GetProperty("application/json").GetProperty("schema"), RequestTypes[id], id);
            }

            if (op.TryGetProperty("parameters", out var parameters))
            {
                foreach (var p in parameters.EnumerateArray().Where(p => p.TryGetProperty("in", out var i) && i.GetString() == "query"))
                {
                    if (FindProperty(RequestTypes[id], p.GetProperty("name").GetString()!) is { } clr)
                    {
                        Check(clr, p.GetProperty("schema"), id + "?" + p.GetProperty("name").GetString());
                    }
                }
            }
        }

        Assert.True(checkedProperties > 20, $"only {checkedProperties} enum properties checked");
        Assert.True(missing.Count == 0, "Enum values missing from the property's documentation:\n" + string.Join("\n", missing));
    }

    private static void CheckSchema(JsonElement schema, Type type, string where, List<string> missing)
    {
        schema = Deref(schema);
        if (schema.TryGetProperty("type", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() == "array")
        {
            CheckSchema(schema.GetProperty("items"), ElementType(type) ?? type, where + "[]", missing);
            return;
        }

        foreach (var variant in new[] { "anyOf", "oneOf" })
        {
            if (schema.TryGetProperty(variant, out var options) && !schema.TryGetProperty("properties", out _))
            {
                foreach (var option in options.EnumerateArray())
                {
                    CheckSchema(option, type, where, missing);
                }

                return;
            }
        }

        if (!schema.TryGetProperty("properties", out var properties))
        {
            return;
        }

        foreach (var property in properties.EnumerateObject())
        {
            if (type == typeof(Attachment))
            {
                // Attachment has its own converter (it reads files, streams and URLs first); these are what it writes.
                if (!AttachmentWireNames.Contains(property.Name))
                {
                    missing.Add($"{where}.{property.Name} (Attachment)");
                }

                continue;
            }

            var clr = FindProperty(type, property.Name);
            if (clr is null)
            {
                missing.Add($"{where}.{property.Name} ({type.Name})");
                continue;
            }

            var propertyType = Unwrap(clr.PropertyType);
            if (IsMap(propertyType))
            {
                continue; // free-form maps: keys are the caller's
            }

            CheckSchema(property.Value, ElementType(propertyType) ?? propertyType, where + "." + property.Name, missing);
        }
    }

    private static readonly HashSet<string> AttachmentWireNames = new() { "filename", "content", "content_type", "content_id" };

    private static JsonElement Deref(JsonElement schema)
    {
        while (schema.TryGetProperty("$ref", out var reference))
        {
            var name = reference.GetString()!.Split('/')[^1];
            schema = Spec.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(name);
        }

        return schema;
    }

    private static PropertyInfo? FindProperty(Type type, string jsonName) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name == jsonName);

    private static Type Unwrap(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Optional<>) ? type.GetGenericArguments()[0] : type;
    }

    private static bool IsMap(Type type) =>
        type.IsGenericType && type.GetGenericArguments().Length == 2 && type.GetGenericArguments()[0] == typeof(string)
        || type == typeof(JsonElement);

    private static Type? ElementType(Type type)
    {
        if (type == typeof(string) || type == typeof(AddressList))
        {
            return null;
        }

        var enumerable = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEnumerable<>)
            ? type
            : type.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
        return enumerable?.GetGenericArguments()[0];
    }
}
