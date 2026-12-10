// An ASP.NET Core minimal API that sends email and receives isent webhooks.
// Configuration (appsettings.json, user secrets or environment variables such as Isent__ApiKey):
//   "Isent": { "ApiKey": "is_live_...", "Webhooks": { "Secret": "whsec_..." } }
using System.IO;
using Isent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddIsent();          // IsentClient, bound from "Isent"
builder.Services.AddIsentWebhooks();  // WebhookVerifier, bound from "Isent:Webhooks"
var app = builder.Build();

app.MapPost("/welcome", async (string email, IsentClient isent, HttpContext http) =>
{
    var sent = await isent.Emails.SendAsync(new SendEmailRequest
    {
        From = "Acme <hello@mail.acme.com>",
        To = email,
        Subject = "Welcome",
        Html = "<p>Welcome aboard.</p>",
    }, http.RequestAborted);
    return Results.Ok(new { sent.Id });
});

app.MapPost("/webhooks/isent", async (HttpRequest request, WebhookVerifier verifier, ILogger<Program> log) =>
{
    // Verify the raw body: reading it as a model first would change the bytes that were signed.
    using var reader = new StreamReader(request.Body);
    var body = await reader.ReadToEndAsync(request.HttpContext.RequestAborted);

    WebhookEvent evt;
    try
    {
        evt = verifier.VerifyHeaders(body, name => request.Headers[name]);
    }
    catch (WebhookVerificationException e)
    {
        if (log.IsEnabled(LogLevel.Warning))
        {
            log.LogWarning("Rejected a webhook: {Reason}", e.ReasonCode);
        }

        return Results.BadRequest();
    }

    // Each line is built only when its level is enabled (CA1873).
    if (evt is EmailBouncedEvent bounced)
    {
        if (log.IsEnabled(LogLevel.Warning))
        {
            log.LogWarning("Bounced {EmailId}: {Type}", bounced.Data.EmailId, bounced.Data.Event?.BounceType);
        }
    }
    else if (log.IsEnabled(LogLevel.Information))
    {
        switch (evt)
        {
            case EmailDeliveredEvent delivered:
                log.LogInformation("Delivered {EmailId} to {To}", delivered.Data.EmailId, string.Join(", ", delivered.Data.To));
                break;
            case ContactCreatedEvent created:
                log.LogInformation("New contact {Email}", created.Data.Email);
                break;
            default:
                log.LogInformation("Received {Type}", evt.Type);
                break;
        }
    }

    return Results.NoContent(); // any 2xx acknowledges the delivery
});

app.Run();
