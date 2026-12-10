// Sends an email, then lists the latest ones. Run with ISENT_API_KEY set (an is_test_ key sends nothing for real):
//   ISENT_API_KEY=is_test_... dotnet run --project examples/Quickstart -- you@example.com
using System;
using System.Threading;
using Isent;

using var cancel = new CancellationTokenSource(TimeSpan.FromMinutes(1));
var to = args.Length > 0 ? args[0] : "delivered@example.com";

using var isent = new IsentClient(); // reads ISENT_API_KEY

try
{
    var sent = await isent.Emails.SendAsync(new SendEmailRequest
    {
        From = "Acme <hello@mail.acme.com>",
        To = to,
        Subject = "Hello from isent",
        Html = "<p>It works.</p>",
        Tags = new[] { new EmailTag("category", "quickstart") },
    }, cancel.Token);
    Console.WriteLine($"Sent {sent.Id} (replayed: {sent.Response?.IdempotentReplayed}, requests left: {sent.Response?.RateLimit.Remaining})");

    await foreach (var email in isent.Emails.ListAllAsync(new ListEmailsRequest { Limit = 10 }, cancel.Token))
    {
        Console.WriteLine($"{email.CreatedAt:u}  {email.Id}  {email.Subject}");
    }
}
catch (IsentException e)
{
    Console.Error.WriteLine($"{e.Name} ({e.StatusCode}): {e.Message} [request {e.RequestId}]");
    Environment.ExitCode = 1;
}
