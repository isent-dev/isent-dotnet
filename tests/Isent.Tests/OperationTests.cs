using System.Threading.Tasks;

namespace Isent.Tests;

public class OperationTests
{
    [Theory]
    [MemberData(nameof(Operations.Ids), MemberType = typeof(Operations))]
    public async Task Sends_the_method_path_query_and_body(string operationId)
    {
        var op = Operations.Get(operationId);
        using var t = new TestClient();

        await op.Invoke(t.Client);

        var request = Assert.Single(t.Requests);
        Assert.Equal(op.Method, request.Method.Method);
        Assert.Equal(op.PathAndQuery, request.PathAndQuery);
        Assert.Equal("api.test", request.Uri.Host);
        if (op.Body is null)
        {
            Assert.Null(request.Body);
            Assert.Null(request.Header("Content-Type"));
        }
        else
        {
            JsonAssert.Equal(op.Body, request.Body);
            Assert.Equal("application/json", request.Header("Content-Type"));
        }

        Assert.Equal("Bearer is_test_key", request.Header("Authorization"));
        Assert.Equal("application/json", request.Header("Accept"));
        Assert.Equal("isent-dotnet/" + IsentClient.Version, request.Header("User-Agent"));
        Assert.Equal(op.Idempotent, request.Header("Idempotency-Key") is not null);
    }

    [Fact]
    public async Task Path_segments_are_percent_encoded_but_keep_at_and_plus()
    {
        using var t = new TestClient();
        await t.Client.Contacts.GetAsync("a b/c?d#e");
        await t.Client.Suppressions.DeleteAsync("zoë+x@example.com");
        Assert.Equal("/v1/contacts/a%20b%2Fc%3Fd%23e", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/suppressions/zo%C3%AB+x@example.com", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Empty_ids_are_rejected_before_sending()
    {
        using var t = new TestClient();
        await Assert.ThrowsAsync<System.ArgumentException>(() => t.Client.Domains.GetAsync(" "));
        await Assert.ThrowsAsync<System.ArgumentNullException>(() => t.Client.Domains.GetAsync(null!));
        await Assert.ThrowsAsync<System.ArgumentNullException>(() => t.Client.Domains.CreateAsync(null!));
        Assert.Empty(t.Requests);
    }

    [Theory]
    [InlineData(".")]
    [InlineData("..")]
    public async Task Dot_segments_are_not_ids(string id)
    {
        using var t = new TestClient();
        var error = await Assert.ThrowsAsync<System.ArgumentException>(() => t.Client.Domains.GetAsync(id));
        Assert.Contains("not a valid id", error.Message, System.StringComparison.Ordinal);
        await Assert.ThrowsAsync<System.ArgumentException>(() => t.Client.Webhooks.Deliveries.ReplayAsync("wh_1", id));
        await Assert.ThrowsAsync<System.ArgumentException>(() => t.Client.Contacts.Topics.ListAsync(id));
        Assert.Empty(t.Requests);
        await t.Client.Domains.GetAsync("...");
        Assert.Equal("/v1/domains/...", t.Requests[0].PathAndQuery);
    }

    [Fact]
    public async Task Optional_query_and_body_can_be_left_out()
    {
        using var t = new TestClient();
        await t.Client.Emails.ListAsync();
        await t.Client.Broadcasts.SendAsync("bc_1");
        Assert.Equal("/v1/emails", t.Requests[0].PathAndQuery);
        JsonAssert.Equal("{}", t.Requests[1].Body);
    }

    [Fact]
    public async Task Every_overload_takes_options_and_a_cancellation_token()
    {
        using var t = new TestClient();
        var options = new RequestOptions { Headers = new System.Collections.Generic.Dictionary<string, string> { ["X-Trace"] = "1" } };
        await t.Client.Domains.GetAsync("dom_1", options, TestContext.Current.CancellationToken);
        await t.Client.Domains.GetAsync("dom_1", TestContext.Current.CancellationToken);
        Assert.Equal("1", t.Requests[0].Header("X-Trace"));
        Assert.Null(t.Requests[1].Header("X-Trace"));
    }
}
