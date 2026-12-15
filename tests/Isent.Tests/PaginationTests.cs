using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.Tests;

public class PaginationTests
{
    private static string Page(bool hasMore, params string[] ids) =>
        $$"""{"object":"list","has_more":{{(hasMore ? "true" : "false")}},"data":[{{string.Join(",", ids.Select(id => $$"""{"id":"{{id}}"}"""))}}]}""";

    [Fact]
    public async Task ListAllAsync_follows_after_with_the_last_id_while_has_more_keeping_the_query()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(200, Page(true, "con_1", "con_2"))
            .Respond(200, Page(true, "con_3"))
            .Respond(200, Page(false, "con_4")));
        var ids = new List<string>();
        await foreach (var contact in t.Client.Contacts.ListAllAsync(new ListContactsRequest { Limit = 2, Search = "a b" }))
        {
            ids.Add(contact.Id);
        }

        Assert.Equal(new[] { "con_1", "con_2", "con_3", "con_4" }, ids);
        Assert.Equal(new[]
        {
            "/v1/contacts?search=a%20b&limit=2",
            "/v1/contacts?search=a%20b&limit=2&after=con_2",
            "/v1/contacts?search=a%20b&limit=2&after=con_3",
        }, t.Requests.Select(r => r.PathAndQuery));
    }

    [Fact]
    public async Task ListAllAsync_is_lazy()
    {
        using var t = new TestClient(new StubHandler().Respond(200, Page(true, "em_1", "em_2")).Respond(200, Page(false, "em_3")));
        var all = t.Client.Emails.ListAllAsync();
        Assert.Empty(t.Requests);
        await foreach (var email in all)
        {
            Assert.Equal("em_1", email.Id);
            break;
        }

        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task ListAllAsync_stops_on_an_empty_page_even_if_it_says_has_more()
    {
        using var t = new TestClient(new StubHandler().Respond(200, Page(true)));
        var count = 0;
        await foreach (var _ in t.Client.Suppressions.ListAllAsync())
        {
            count++;
        }

        Assert.Equal(0, count);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Every_paginated_operation_pages()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b"))
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b"))
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b"))
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b"))
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b"))
            .Respond(200, Page(true, "a")).Respond(200, Page(false, "b")));
        Assert.Equal(2, await Count(t.Client.Emails.ListAllAsync()));
        Assert.Equal(2, await Count(t.Client.ReceivedEmails.ListAllAsync(new ListReceivedEmailsRequest { DomainId = "dom_1" })));
        Assert.Equal(2, await Count(t.Client.Contacts.ListAllAsync()));
        Assert.Equal(2, await Count(t.Client.Broadcasts.ListAllAsync()));
        Assert.Equal(2, await Count(t.Client.Suppressions.ListAllAsync()));
        Assert.Equal(2, await Count(t.Client.Webhooks.Deliveries.ListAllAsync("wh_1")));
        Assert.Equal(new[]
        {
            "/v1/emails", "/v1/emails?after=a",
            "/v1/received-emails?domain_id=dom_1", "/v1/received-emails?domain_id=dom_1&after=a",
            "/v1/contacts", "/v1/contacts?after=a",
            "/v1/broadcasts", "/v1/broadcasts?after=a",
            "/v1/suppressions", "/v1/suppressions?after=a",
            "/v1/webhooks/wh_1/deliveries", "/v1/webhooks/wh_1/deliveries?after=a",
        }, t.Requests.Select(r => r.PathAndQuery));
    }

    [Fact]
    public async Task ListAllAsync_honours_cancellation_between_pages()
    {
        using var cts = new CancellationTokenSource();
        using var t = new TestClient(new StubHandler().Respond(200, Page(true, "a")).Respond(200, Page(false, "b")));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in t.Client.Emails.ListAllAsync(cancellationToken: cts.Token))
            {
                cts.Cancel();
            }
        });
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Errors_surface_from_the_page_that_failed()
    {
        using var t = new TestClient(new StubHandler().Respond(200, Page(true, "a")).Respond(401, """{"name":"invalid_api_key","message":"No."}"""));
        var seen = new List<string>();
        var error = await Assert.ThrowsAsync<IsentException>(async () =>
        {
            await foreach (var email in t.Client.Emails.ListAllAsync())
            {
                seen.Add(email.Id);
            }
        });
        Assert.Equal(new[] { "a" }, seen);
        Assert.Equal(IsentErrorNames.InvalidApiKey, error.Name);
    }

    private static async Task<int> Count<T>(IAsyncEnumerable<T> items)
    {
        var n = 0;
        await foreach (var _ in items)
        {
            n++;
        }

        return n;
    }
}
