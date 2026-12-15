# isent for .NET

The official .NET SDK for the [isent](https://isent.dev) email API.

- `HttpClient` and `System.Text.Json` only. Targets .NET 8+ and .NET Standard 2.0 (.NET Framework 4.6.2+).
- Every API operation, `async` with a `CancellationToken`, with typed requests and responses.
- Automatic idempotency keys, safe retries and a timeout.
- `IAsyncEnumerable` pagination, attachment helpers and webhook verification.
- `Isent.Extensions.DependencyInjection` for `IHttpClientFactory`, `IOptions` and configuration.

## Install

```sh
dotnet add package Isent
# ASP.NET Core and other hosts:
dotnet add package Isent.Extensions.DependencyInjection
```

## Quickstart

```csharp
using Isent;

using var isent = new IsentClient("is_live_..."); // or set ISENT_API_KEY and call new IsentClient()

var sent = await isent.Emails.SendAsync(new SendEmailRequest
{
    From = "Acme <hello@mail.acme.com>",
    To = "amira@example.com",
    Subject = "Welcome to Acme",
    Html = "<p>Thanks for signing up.</p>",
});

Console.WriteLine(sent.Id);
```

Keep your API key on the server. Test keys (`is_test_...`) work the same way as live keys (`is_live_...`).
Create one client and reuse it: it is thread-safe and keeps its connections.

### Options

```csharp
using var isent = new IsentClient(new IsentClientOptions
{
    ApiKey = "is_live_...",                 // default: ISENT_API_KEY
    BaseUrl = "https://api.isent.dev/v1",   // default: ISENT_BASE_URL, else this
    Timeout = TimeSpan.FromSeconds(30),     // per attempt
    MaxRetries = 2,                         // retries after the first attempt
    DefaultHeaders = { ["X-Team"] = "growth" }, // sent with every request
});

// Or on your own HttpClient (the client does not dispose it). Its handler must not follow redirects
// (new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) and must not carry default
// Authorization headers or ambient credentials, so attachment URL downloads stay credential-free.
using var isent2 = new IsentClient(httpClient, new IsentClientOptions { ApiKey = "is_live_..." });
```

Every method has an overload that takes `RequestOptions` before the `CancellationToken`:

```csharp
await isent.Domains.GetAsync("dom_123", new RequestOptions
{
    Timeout = TimeSpan.FromSeconds(5),      // per attempt, for this call
    MaxRetries = 0,                         // retries for this call
    Headers = new Dictionary<string, string> { ["X-Trace-Id"] = traceId },
}, cancellationToken);
```

### Resources

`Emails`, `ReceivedEmails` (with `ReceivedEmails.Attachments`), `Domains`, `ApiKeys`, `Contacts` (with `Contacts.Topics`),
`Segments` (with `Segments.Contacts`), `Topics`,
`Broadcasts`, `Templates`, `Events`, `Webhooks` (with `Webhooks.Deliveries`) and `Suppressions`. Methods follow the API
reference: `ListAsync`, `CreateAsync`, `GetAsync`, `UpdateAsync`, `DeleteAsync` and actions such as
`Emails.CancelAsync`, `Domains.VerifyAsync`, `Broadcasts.SendAsync`, `Templates.PublishAsync`,
`Webhooks.RotateSecretAsync` and `Webhooks.Deliveries.ReplayAsync`.

Requests and responses are records with `init` properties. Properties are PascalCase in C# and snake_case on the wire;
the keys of free-form maps (contact `Properties`, email `Headers`, template `Variables`, segment `Filter`, event
`Payload`) are sent exactly as you write them.

`To`, `Cc`, `Bcc` and `ReplyTo` are lists of addresses, always sent as JSON arrays; assign a string for one address:
`To = "a@example.com"` or `To = new[] { "a@...", "b@..." }`.

### Updates: leave, set or clear

In update requests a property you do not set is left out, so the field keeps its value. Set it to send it, empty
values included: `Html = ""` makes a template text-only and `Variables = []` removes its variables. Fields the API lets
you clear take `null` explicitly:

```csharp
await isent.Contacts.UpdateAsync("con_123", new UpdateContactRequest
{
    FirstName = "Amira", // sent
    LastName = null,     // sent as null: clears it
    // Unsubscribed not set: left alone
});
```

Those properties are `Optional<T>`; `IsSet` tells "not set" from "set to null".

## Errors

Every failure throws an `IsentException`:

```csharp
try
{
    await isent.Domains.GetAsync("dom_missing", cancellationToken);
}
catch (IsentException e) when (e.Name == IsentErrorNames.NotFound)
{
    Console.WriteLine($"{e.StatusCode} {e.Message} (request {e.RequestId})");
}
```

| Property | |
|---|---|
| `Name` | The API's error name (`validation_error`, `not_found`, `rate_limit_exceeded`, ...; constants in `IsentErrorNames`). Names this version does not know are kept as sent. |
| `Message` | What went wrong. |
| `StatusCode` | The HTTP status; null when no response arrived. |
| `RequestId` | `x-request-id` (else `x-vercel-id`), for support. |
| `Headers` | The response headers (case-insensitive). |

Errors raised by the client itself: `missing_api_key` (from the constructor), `network_error`, `timeout`,
`invalid_attachment` and `unknown_error` (a response that is not the API's JSON). Canceling your
`CancellationToken` throws `OperationCanceledException`, as in the rest of .NET. A 3xx answer is an error with that
status: the client does not follow redirects (the API key would go along). An `HttpClient` of your own cannot be
checked up front: when its handler follows a redirect anyway (`AllowAutoRedirect`, on by default in
`HttpClientHandler`), the call throws `unknown_error` instead of returning the other server's answer.

An id that is empty, `.` or `..` throws `ArgumentException` and nothing is sent: once the URL is normalised it would
reach another endpoint.

## Response headers

Results carry their response in `Response`:

```csharp
var sent = await isent.Emails.SendAsync(request, cancellationToken);
var response = sent.Response!;
var replayed = response.IdempotentReplayed;   // true when the API answered from an earlier request with the same key
var remaining = response.RateLimit.Remaining; // ratelimit-limit / -remaining / -reset
var requestId = response.RequestId;
var custom = response.Header("x-custom");     // any header
```

`Response` takes no part in equality or `ToString()`.

## Retries and timeouts

GET requests, and the POSTs that carry an `Idempotency-Key` (`Emails.SendAsync`, `Emails.BatchAsync`,
`Events.SendAsync`), are retried up to `MaxRetries` times (default 2) on 429, on 5xx except 501, and on network errors
and timeouts. The client waits as long as `retry-after` asks (seconds or an HTTP date in any of the three forms of RFC 9110, read as
GMT); when that is more than 60
seconds it throws instead of waiting. Without `retry-after` it waits a random time up to 0.5 s, doubling each retry, up
to 8 s. Other requests are never retried. Each attempt has its own `Timeout` (default 30 s). `RequestOptions.MaxRetries`
and `RequestOptions.Timeout` override both for one call.

## Idempotency

`Emails.SendAsync`, `Emails.BatchAsync` and `Events.SendAsync` get an `Idempotency-Key` (a UUID v7) for every call, reused
by its retries, so a retry never sends twice. Pass your own to make a send safe to repeat across calls or processes:

```csharp
await isent.Emails.SendAsync(request, new RequestOptions { IdempotencyKey = $"welcome-{userId}" }, cancellationToken);
```

Only a per-call key overrides the generated one: `RequestOptions.IdempotencyKey`, or an `Idempotency-Key` in
`RequestOptions.Headers` (the option wins when both are set). A blank key counts as none. The key is sent exactly once.
An `Idempotency-Key` in `DefaultHeaders` is never sent, by any operation: on these three one fixed key would turn every
later send into a replay of the first, and no other operation takes a key.

## Pagination

`ListAsync` returns one page (`Data`, `HasMore`). On the lists that page (sent and received emails, contacts, broadcasts,
suppressions and webhook deliveries), `ListAllAsync` returns every item, fetching pages as you go:

```csharp
await foreach (var contact in isent.Contacts.ListAllAsync(new ListContactsRequest { SegmentId = "seg_123" }, cancellationToken))
{
    Console.WriteLine(contact.Email);
}
```

## Received email

Use a live full-access key. List retained messages with `ReceivedEmails.ListAsync` or `ListAllAsync`, filtering by
`Recipient`, `DomainId` or `Query`. Use the email ID from the list or an `email.received` event to retrieve its content.

```csharp
var email = await isent.ReceivedEmails.GetAsync(emailId, cancellationToken);
foreach (var file in email.Attachments)
{
    if (file.Available && file.Id is string attachmentId)
    {
        var download = await isent.ReceivedEmails.Attachments.DownloadAsync(email.Id, attachmentId, cancellationToken);
        ReadOnlyMemory<byte> bytes = download.Content;
    }
}
```

The API serves files up to 10 MiB. The SDK buffers each file in memory. Files can expire between calls
and return `not_found`. Treat sender-provided HTML, filenames and file contents as untrusted.

## Sandbox preview

Use a test-mode key without a domain restriction. `Emails.SimulateAsync` renders a preview and returns an unsigned
sample event without storing the message, delivering email or calling a webhook.

```csharp
var simulation = await isent.Emails.SimulateAsync(new SimulateEmailRequest
{
    From = "hello@example.com",
    To = "zoe@example.com",
    Subject = "Welcome",
    Text = "Hello!",
    Event = "email.delivered",
}, cancellationToken);
Console.WriteLine(simulation.Preview.Subject);
```

## Attachments

```csharp
await isent.Emails.SendAsync(new SendEmailRequest
{
    From = "Acme <billing@mail.acme.com>",
    To = "amira@example.com",
    Subject = "Your invoice",
    Html = "<img src='cid:logo' alt='Acme'><p>Attached.</p>",
    Attachments = new[]
    {
        Attachment.FromFile("invoices/2026-12.pdf"),                       // name from the path
        Attachment.FromBytes(csvBytes, "usage.csv", "text/csv"),
        Attachment.FromStream(stream, "report.xlsx"),
        Attachment.FromBase64(base64, "logo.png", "image/png").WithContentId("logo"),
        Attachment.FromUrl(new Uri("https://files.acme.com/terms.pdf")), // downloaded first
    },
}, cancellationToken);
```

Call `.WithContentId("logo")` on any attachment to reference it in HTML as `cid:logo`. Use a unique ID per email,
1–78 characters, optionally ending in `@domain`. Leave out `cid:` and angle brackets when setting the ID. The API
validates the ID and returns it in `EmailAttachment.ContentId`. Omit the call for a regular attachment.

Files, streams and URLs are read when you send, within the call's timeout and cancellation, and sent as base64. A
download follows up to 10 redirects itself, checking each before it is requested (http or https, never from https to
http), and stops past 3 MB, the API's limit for the attachments of one email. A file that cannot be read, a failed or
too large download, a download your own `HttpClient` redirected by itself (unchecked) or content that is not base64
throws `invalid_attachment`. `Emails.BatchAsync` takes `BatchEmailRequest`, which has no attachments and no
`ScheduledAt`: the API refuses both in a batch.

## Webhooks

Verify each webhook request with your endpoint's signing secret, on the raw body exactly as received
([Standard Webhooks](https://www.standardwebhooks.com): HMAC-SHA256, timestamps within 5 minutes either way):

```csharp
var verifier = new WebhookVerifier("whsec_...");   // reuse it; thread-safe
WebhookEvent evt = verifier.VerifyHeaders(body, name => request.Headers[name]);

switch (evt)
{
    case EmailDeliveredEvent delivered: /* delivered.Data.EmailId */ break;
    case EmailBouncedEvent bounced:     /* bounced.Data.Event?.BounceType */ break;
    case ContactCreatedEvent created:   /* created.Data.Email */ break;
    case UnknownWebhookEvent other:     /* a type this version does not know: other.Data */ break;
}
```

A request that does not verify throws `WebhookVerificationException`, with `Reason` (`MissingHeaders`,
`InvalidTimestamp`, `TimestampTooOld`, `TimestampTooNew`, `InvalidSignature`, `InvalidPayload`). `verifier.Sign(...)`
signs payloads for your tests. `isent.Webhooks.Verify(body, headers, secret)` is a one-off shortcut.

### ASP.NET Core

```csharp
builder.Services.AddIsentWebhooks(); // a WebhookVerifier from "Isent:Webhooks:Secret"

app.MapPost("/webhooks/isent", async (HttpRequest request, WebhookVerifier verifier) =>
{
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync();
    try
    {
        var evt = verifier.VerifyHeaders(body, name => request.Headers[name]);
        // handle evt
        return Results.NoContent();
    }
    catch (WebhookVerificationException)
    {
        return Results.BadRequest();
    }
});
```

The full app is in [`examples/WebhooksMinimalApi`](examples/WebhooksMinimalApi/Program.cs).

## Dependency injection

`Isent.Extensions.DependencyInjection` registers `IsentClient` as a typed client of `IHttpClientFactory`, with
`IsentClientOptions` bound from the `"Isent"` configuration section, then your changes:

```csharp
builder.Services.AddIsent(o => o.MaxRetries = 3);
```

```json
{
  "Isent": {
    "ApiKey": "is_live_...",
    "Timeout": "00:00:15",
    "DefaultHeaders": { "X-Team": "growth" },
    "Webhooks": { "Secret": "whsec_..." }
  }
}
```

Inject `IsentClient` where you need it (it is transient, like every typed client). `AddIsent` returns the
`IHttpClientBuilder`, so you can add handlers to the `"Isent"` HTTP client; its primary handler does not follow
redirects. Keep the API key in user secrets, the
environment (`Isent__ApiKey`) or a vault rather than in `appsettings.json`.

## Development

The solution builds and tests in the official .NET SDK image; no local .NET install is needed:

```sh
docker run --rm -v "$PWD:/repo" -w /repo mcr.microsoft.com/dotnet/sdk:8.0 \
  sh -c 'dotnet format Isent.sln --verify-no-changes && dotnet build Isent.sln -c Release && dotnet test Isent.sln -c Release --no-build'
```

The contract scenarios in `tests/contract` run against a Prism mock of the spec when `ISENT_CONTRACT_URL` points at
it (without it they are skipped):

```sh
./tests/contract/prism/node_modules/.bin/prism mock -h 127.0.0.1 -p 4010 openapi/isent.openapi.json &
ISENT_CONTRACT_URL=http://127.0.0.1:4010 dotnet test tests/Isent.ContractTests -c Release
```

## License

MIT
