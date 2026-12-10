using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Isent.Internal;

namespace Isent.Tests;

public class ClientTests
{
    [Fact]
    public void Without_a_key_the_client_fails_with_missing_api_key()
    {
        using var _ = new EnvironmentVariable("ISENT_API_KEY", null);
        var error = Assert.Throws<IsentException>(() => new IsentClient());
        Assert.Equal(IsentErrorNames.MissingApiKey, error.Name);
        Assert.Null(error.StatusCode);
        Assert.Contains("ISENT_API_KEY", error.Message, StringComparison.Ordinal);
        Assert.Throws<IsentException>(() => new IsentClient("  "));
    }

    [Fact]
    public async Task The_key_and_base_url_fall_back_to_the_environment()
    {
        using var key = new EnvironmentVariable("ISENT_API_KEY", "is_test_env");
        using var url = new EnvironmentVariable("ISENT_BASE_URL", "https://env.test/v1/");
        var handler = new StubHandler();
        using var http = new HttpClient(handler);
        using var client = new IsentClient(http);
        Assert.Equal("https://env.test/v1", client.BaseUrl);
        await client.Domains.ListAsync();
        Assert.Equal("https://env.test/v1/domains", handler.Requests[0].Uri.ToString());
        Assert.Equal("Bearer is_test_env", handler.Requests[0].Header("Authorization"));
    }

    [Fact]
    public void The_default_base_url_is_the_production_api()
    {
        using var _ = new EnvironmentVariable("ISENT_BASE_URL", null);
        using var client = new IsentClient("is_test_x");
        Assert.Equal("https://api.isent.dev/v1", client.BaseUrl);
        Assert.Equal(TimeSpan.FromSeconds(30), client.Http.Timeout);
        Assert.Equal(2, client.Http.MaxRetries);
        var defaultHandler = IsentClient.CreateHandler();
        var (follows, cookies) = defaultHandler switch
        {
            HttpClientHandler h => (h.AllowAutoRedirect, h.UseCookies),
            SocketsHttpHandler s => (s.AllowAutoRedirect, s.UseCookies),
            _ => throw new InvalidOperationException(defaultHandler.GetType().FullName),
        };
        Assert.False(follows);
        Assert.False(cookies);
    }

    [Fact]
    public async Task A_redirect_followed_by_your_own_HttpClient_is_an_error_not_the_answer()
    {
        // What HttpClientHandler does with AllowAutoRedirect: it re-sends the request elsewhere and answers from there.
        var handler = new StubHandler().Respond((request, _) =>
        {
            request.RequestUri = new Uri("https://user:secret_pass@elsewhere.test/v1/domains?token=secret_query#frag");
            var response = StubHandler.Response(200, """{"object":"list","has_more":false,"data":[]}""");
            response.RequestMessage = request;
            return Task.FromResult(response);
        });
        using var t = new TestClient(handler);
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.UnknownError, error.Name);
        Assert.Contains("AllowAutoRedirect = false", error.Message, StringComparison.Ordinal);
        Assert.Contains("https://elsewhere.test", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret_pass", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("/v1/domains", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("secret_query", error.Message, StringComparison.Ordinal);
        Assert.Single(t.Requests); // not retried

        // A handler that answers from the URL it was given is not a redirect.
        using var same = new TestClient(new StubHandler().Respond((request, _) =>
        {
            var response = StubHandler.Response(200, """{"object":"list","has_more":false,"data":[]}""");
            response.RequestMessage = request;
            return Task.FromResult(response);
        }));
        await same.Client.Domains.ListAsync();
    }

    [Fact]
    public void The_version_is_the_packages_without_build_metadata()
    {
        var props = System.Xml.Linq.XDocument.Load(System.IO.Path.Combine(Repo.Root, "src", "Directory.Build.props"));
        var version = props.Descendants("Version").Single().Value;
        Assert.Equal(version, IsentClient.Version);
        Assert.Equal("isent-dotnet/" + version, IsentHttp.UserAgent);
        Assert.Equal("1.2.3", IsentClient.VersionOf("1.2.3+0123abcd", null));
        Assert.Equal("1.0.0-rc.1", IsentClient.VersionOf("1.0.0-rc.1", null));
        Assert.Equal("4.5.6", IsentClient.VersionOf(null, new Version(4, 5, 6, 0)));
        Assert.Equal("0.0.0", IsentClient.VersionOf(" ", null));
    }

    [Fact]
    public async Task The_clients_own_HttpClient_does_not_follow_redirects()
    {
        int port;
        using (var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0))
        {
            probe.Start();
            port = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        }

        using var listener = new System.Net.HttpListener();
        listener.Prefixes.Add($"http://127.0.0.1:{port}/");
        listener.Start();
        var paths = new List<string>();
        var serve = Task.Run(async () =>
        {
            while (true)
            {
                System.Net.HttpListenerContext context;
                try
                {
                    context = await listener.GetContextAsync();
                }
                catch (Exception e) when (e is System.Net.HttpListenerException or ObjectDisposedException or InvalidOperationException)
                {
                    return;
                }

                lock (paths)
                {
                    paths.Add(context.Request.Url!.AbsolutePath);
                }

                if (context.Request.Url!.AbsolutePath == "/v1/domains")
                {
                    context.Response.StatusCode = 302;
                    context.Response.RedirectLocation = $"http://127.0.0.1:{port}/elsewhere";
                }
                else
                {
                    var body = System.Text.Encoding.UTF8.GetBytes("""{"object":"list","has_more":false,"data":[]}""");
                    context.Response.ContentType = "application/json";
                    await context.Response.OutputStream.WriteAsync(body);
                }

                context.Response.Close();
            }
        });

        using (var client = new IsentClient(new IsentClientOptions { ApiKey = "is_test_x", BaseUrl = $"http://127.0.0.1:{port}/v1", MaxRetries = 0 }))
        {
            var error = await Assert.ThrowsAsync<IsentException>(() => client.Domains.ListAsync());
            Assert.Equal(302, error.StatusCode);
        }

        listener.Stop();
        await serve;
        Assert.Equal(new[] { "/v1/domains" }, paths);
    }

    [Fact]
    public void Invalid_settings_are_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new IsentClient((IsentClientOptions)null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IsentClient(new IsentClientOptions { ApiKey = "k", MaxRetries = -1 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new IsentClient(new IsentClientOptions { ApiKey = "k", Timeout = TimeSpan.Zero }));
        Assert.Throws<ArgumentException>(() => new IsentClient(new IsentClientOptions { ApiKey = "k", BaseUrl = "not a url" }));
    }

    [Fact]
    public void Owned_http_client_is_disposed_when_constructor_validation_fails()
    {
        using var _ = new EnvironmentVariable("ISENT_API_KEY", null);
        var invalid = new[]
        {
            new IsentClientOptions(),
            new IsentClientOptions { ApiKey = "k", Timeout = TimeSpan.Zero },
            new IsentClientOptions { ApiKey = "k", MaxRetries = -1 },
            new IsentClientOptions { ApiKey = "k", BaseUrl = "not a url" },
        };
        foreach (var options in invalid)
        {
            var ownedHandler = new TrackingHandler();
            using var ownedHttp = new HttpClient(ownedHandler, disposeHandler: true);
            Assert.ThrowsAny<Exception>(() => new IsentClient(ownedHttp, ownsHttpClient: true, options));
            Assert.True(ownedHandler.Disposed);

            var externalHandler = new TrackingHandler();
            using var externalHttp = new HttpClient(externalHandler, disposeHandler: true);
            Assert.ThrowsAny<Exception>(() => new IsentClient(externalHttp, options));
            Assert.False(externalHandler.Disposed);
        }
    }

    private sealed class TrackingHandler : HttpMessageHandler
    {
        public bool Disposed { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage());

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }

    [Fact]
    public async Task Default_and_per_call_headers_are_sent_but_authorization_stays_the_clients()
    {
        using var t = new TestClient(configure: o =>
        {
            o.DefaultHeaders["X-Team"] = "a";
            o.DefaultHeaders["Authorization"] = "Bearer someone-else";
        });
        await t.Client.Domains.ListAsync(new RequestOptions { Headers = new Dictionary<string, string> { ["x-team"] = "b", ["User-Agent"] = "mine/1" } });
        var request = t.Requests[0];
        Assert.Equal("b", request.Header("X-Team"));
        Assert.Equal("mine/1", request.Header("User-Agent"));
        Assert.Equal("Bearer is_test_key", request.Header("Authorization"));
    }

    [Theory]
    [InlineData("Bad Name", "ok")]
    [InlineData("X-Injected\r\nHeader", "ok")]
    [InlineData("X-Test", "line1\r\nX-Evil: 1")]
    [InlineData("X-Test", "line1\nX-Evil: 1")]
    [InlineData("X-Test", "nul\0byte")]
    public async Task Invalid_header_names_and_control_characters_are_rejected(string name, string value)
    {
        Assert.Throws<ArgumentException>(() => new TestClient(configure: o => o.DefaultHeaders[name] = value));
        using var t = new TestClient();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            t.Client.Domains.ListAsync(new RequestOptions { Headers = new Dictionary<string, string> { [name] = value } }));
        Assert.Empty(t.Requests);
    }

    [Theory]
    [InlineData("key\r\nX-Evil: 1")]
    [InlineData("key\nX-Evil: 1")]
    [InlineData("key\0evil")]
    [InlineData("\r\n")]
    [InlineData(" \n ")]
    [InlineData("\0")]
    public async Task Control_characters_in_idempotency_key_are_rejected(string badKey)
    {
        using var t = new TestClient();
        await Assert.ThrowsAsync<ArgumentException>(() =>
            t.Client.Emails.SendAsync(new SendEmailRequest { From = "a@b.c", To = "c@d.e", Subject = "s", Text = "t" },
                new RequestOptions { IdempotencyKey = badKey }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            t.Client.Domains.ListAsync(new RequestOptions { IdempotencyKey = badKey }));
        Assert.Empty(t.Requests);
    }
}

public class ErrorTests
{
    [Fact]
    public async Task An_api_error_carries_name_message_status_request_id_and_headers()
    {
        using var t = new TestClient(new StubHandler().Respond(404, """{"statusCode":0,"name":"not_found","message":"No such domain."}""",
            new Dictionary<string, string> { ["x-request-id"] = "req_1", ["ratelimit-remaining"] = "9" }));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.GetAsync("dom_x"));
        Assert.Equal(IsentErrorNames.NotFound, error.Name);
        Assert.Equal("No such domain.", error.Message);
        Assert.Equal(404, error.StatusCode); // the HTTP status, not the body's copy
        Assert.Equal("req_1", error.RequestId);
        Assert.Equal("9", error.Headers["ratelimit-remaining"]);
        Assert.Equal("9", error.Headers["RateLimit-Remaining"]);
        Assert.Contains("not_found (404)", error.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_request_id_falls_back_to_x_vercel_id()
    {
        using var t = new TestClient(new StubHandler().Respond(400, """{"name":"validation_error","message":"Bad."}""", new Dictionary<string, string> { ["x-vercel-id"] = "fra1::abc" }));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal("fra1::abc", error.RequestId);
    }

    [Fact]
    public async Task Unknown_error_names_are_kept()
    {
        using var t = new TestClient(new StubHandler().Respond(403, """{"name":"brand_new_error","message":"New."}"""));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal("brand_new_error", error.Name);
    }

    [Theory]
    [InlineData("<html>Bad gateway</html>")]
    [InlineData("")]
    [InlineData("""{"error":"x"}""")]
    public async Task An_error_without_the_usual_body_is_unknown_error(string body)
    {
        using var t = new TestClient(new StubHandler().Respond(418, body), maxRetries: 0);
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.UnknownError, error.Name);
        Assert.Equal(418, error.StatusCode);
        Assert.Contains("418", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_success_that_is_not_json_is_unknown_error()
    {
        using var t = new TestClient(new StubHandler().Respond(200, "<html/>"));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.UnknownError, error.Name);
        Assert.Equal(200, error.StatusCode);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task A_network_failure_is_network_error_after_the_retries()
    {
        var handler = new StubHandler().Throw(new HttpRequestException("refused")).Throw(new IOException("reset")).Throw(new HttpRequestException("refused"));
        using var t = new TestClient(handler);
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.NetworkError, error.Name);
        Assert.Null(error.StatusCode);
        Assert.Empty(error.Headers);
        Assert.Equal(3, t.Requests.Count);
        Assert.IsType<HttpRequestException>(error.InnerException);
    }

    [Fact]
    public async Task A_slow_answer_is_timeout()
    {
        var handler = new StubHandler().Respond(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHandler.Response(200);
        });
        using var t = new TestClient(handler, maxRetries: 0, timeout: TimeSpan.FromMilliseconds(50));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.Timeout, error.Name);
        Assert.Contains("50 ms", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_per_call_timeout_overrides_the_clients_and_timeouts_are_retried()
    {
        var slow = new Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>(async (_, ct) =>
        {
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHandler.Response(200);
        });
        var handler = new StubHandler().Respond(slow).Respond(200, """{"object":"list","has_more":false,"data":[]}""");
        using var t = new TestClient(handler, timeout: TimeSpan.FromMinutes(5));
        var list = await t.Client.Domains.ListAsync(new RequestOptions { Timeout = TimeSpan.FromMilliseconds(50) });
        Assert.Empty(list.Data);
        Assert.Equal(2, t.Requests.Count);
    }

    [Fact]
    public async Task Cancellation_throws_OperationCanceledException_and_stops_retrying()
    {
        using var cts = new CancellationTokenSource();
        var handler = new StubHandler().Respond(async (_, ct) =>
        {
            cts.Cancel();
            await Task.Delay(TimeSpan.FromSeconds(10), ct);
            return StubHandler.Response(200);
        });
        using var t = new TestClient(handler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Domains.ListAsync(cts.Token));
        Assert.Single(t.Requests);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Domains.ListAsync(cts.Token));
        Assert.Single(t.Requests);
    }

    [Theory]
    [InlineData("is_test_abc\r\nX-Injected: 1")]
    [InlineData("is_test_abc\nX-Injected: 1")]
    [InlineData("is_test_abc\0tail")]
    [InlineData("\r\n")]
    [InlineData(" \r\n ")]
    [InlineData("\r")]
    [InlineData("\n")]
    [InlineData("\0")]
    public void Configured_api_key_rejects_control_characters(string badKey)
    {
        using var _ = new EnvironmentVariable("ISENT_API_KEY", "is_test_valid_ambient");
        Assert.Throws<ArgumentException>(() => new IsentClient(badKey));
        Assert.Throws<ArgumentException>(() => new IsentClient(new IsentClientOptions { ApiKey = badKey }));
    }
}

public class RetryTests
{
    private const string EmptyList = """{"object":"list","has_more":false,"data":[]}""";

    [Theory]
    [InlineData(429)]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    public async Task A_get_is_retried_on_transient_statuses(int status)
    {
        using var t = new TestClient(new StubHandler().Respond(status, """{"name":"x","message":"y"}""").Respond(200, EmptyList));
        await t.Client.Domains.ListAsync();
        Assert.Equal(2, t.Requests.Count);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(409)]
    [InlineData(422)]
    [InlineData(501)]
    public async Task Other_statuses_are_not_retried(int status)
    {
        using var t = new TestClient(new StubHandler().Respond(status, """{"name":"x","message":"y"}"""));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(status, error.StatusCode);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Retries_stop_after_max_retries_and_report_the_last_error()
    {
        var handler = new StubHandler();
        for (var i = 0; i < 5; i++)
        {
            handler.Respond(503, $$"""{"name":"internal_server_error","message":"try {{i}}"}""");
        }

        using var t = new TestClient(handler, maxRetries: 3);
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(4, t.Requests.Count);
        Assert.Equal("try 3", error.Message);
    }

    [Fact]
    public async Task A_post_without_an_idempotency_key_is_never_retried()
    {
        using var t = new TestClient(new StubHandler().Respond(503, """{"name":"x","message":"y"}"""));
        await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.CreateAsync(new CreateDomainRequest { Name = "a.com" }));
        Assert.Single(t.Requests);
        Assert.Null(t.Requests[0].Header("Idempotency-Key"));

        var network = new StubHandler().Throw(new HttpRequestException("x"));
        using var t2 = new TestClient(network);
        await Assert.ThrowsAsync<IsentException>(() => t2.Client.Domains.VerifyAsync("dom_1"));
        Assert.Single(t2.Requests);
    }

    [Fact]
    public async Task A_post_with_an_idempotency_key_is_retried_with_the_same_key()
    {
        using var t = new TestClient(new StubHandler().Respond(500, "oops").Throw(new HttpRequestException("x")).Respond(200, """{"id":"em_1"}"""));
        var sent = await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" });
        Assert.Equal("em_1", sent.Id);
        Assert.Equal(3, t.Requests.Count);
        Assert.Single(t.Requests.Select(r => r.Header("Idempotency-Key")).Distinct());
    }

    [Fact]
    public async Task Retry_after_in_seconds_is_waited_for()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(429, """{"name":"rate_limit_exceeded","message":"Slow down."}""", new Dictionary<string, string> { ["retry-after"] = "3" })
            .Respond(429, """{"name":"rate_limit_exceeded","message":"Slow down."}""", new Dictionary<string, string> { ["retry-after"] = "0.25" })
            .Respond(200, EmptyList));
        await t.Client.Domains.ListAsync();
        Assert.Equal(new[] { TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(250) }, t.Delays);
    }

    [Fact]
    public async Task Retry_after_as_an_http_date_is_waited_for()
    {
        var at = DateTimeOffset.UtcNow.AddSeconds(20).ToString("r");
        using var t = new TestClient(new StubHandler()
            .Respond(503, """{"name":"x","message":"y"}""", new Dictionary<string, string> { ["retry-after"] = at })
            .Respond(200, EmptyList));
        await t.Client.Domains.ListAsync();
        var delay = Assert.Single(t.Delays);
        Assert.InRange(delay, TimeSpan.FromSeconds(17), TimeSpan.FromSeconds(21));
    }

    [Fact]
    public void An_http_date_is_read_as_utc_whatever_the_local_time_zone()
    {
        var now = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero);
        Assert.Equal(TimeSpan.FromSeconds(30), IsentHttp.ParseRetryAfter("Thu, 03 Dec 2026 10:00:30 GMT", now));
        // The same instant written with another offset, and "now" with a non-UTC offset (as local times are).
        Assert.Equal(TimeSpan.FromSeconds(30), IsentHttp.ParseRetryAfter("Thu, 03 Dec 2026 10:00:30 GMT", now.ToOffset(TimeSpan.FromHours(9))));
        Assert.Equal(TimeSpan.Zero, IsentHttp.ParseRetryAfter("Thu, 03 Dec 2026 09:00:00 GMT", now));
        Assert.Equal(TimeSpan.FromSeconds(2), IsentHttp.ParseRetryAfter("2", now));
        Assert.Equal(TimeSpan.Zero, IsentHttp.ParseRetryAfter("-5", now));
        Assert.Null(IsentHttp.ParseRetryAfter("soon", now));
        Assert.Null(IsentHttp.ParseRetryAfter(null, now));
    }

    [Fact]
    public void Retry_after_takes_the_three_http_date_forms_as_gmt_in_any_culture()
    {
        var saved = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("de-DE");
        try
        {
            var now = new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.FromHours(14));
            var at = now.AddSeconds(7);
            Assert.Equal(TimeSpan.FromSeconds(7), IsentHttp.ParseRetryAfter(at.UtcDateTime.ToString("r", CultureInfo.InvariantCulture), now));
            Assert.Equal(TimeSpan.FromSeconds(7), IsentHttp.ParseRetryAfter("Wednesday, 02-Dec-26 20:00:07 GMT", now));
            Assert.Equal(TimeSpan.FromSeconds(7), IsentHttp.ParseRetryAfter("Wed Dec  2 20:00:07 2026", now));

            // A two-digit year is at most 50 years ahead, else in the past century.
            Assert.Equal(new DateTimeOffset(2076, 1, 1, 0, 0, 0, TimeSpan.Zero), IsentHttp.HttpDate("Wednesday, 01-Jan-76 00:00:00 GMT", now));
            Assert.Equal(new DateTimeOffset(1977, 1, 1, 0, 0, 0, TimeSpan.Zero), IsentHttp.HttpDate("Saturday, 01-Jan-77 00:00:00 GMT", now));
            Assert.Null(IsentHttp.HttpDate("Mi, 02 Dez 2026 20:00:07 GMT", now));
            Assert.Null(IsentHttp.HttpDate("2026-12-02T20:00:07Z", now));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public async Task Max_retries_can_be_set_per_call()
    {
        var handler = new StubHandler();
        for (var i = 0; i < 6; i++)
        {
            handler.Respond(503, """{"name":"internal_server_error","message":"down"}""");
        }

        using var t = new TestClient(handler, maxRetries: 2);
        await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync(new RequestOptions { MaxRetries = 0 }));
        Assert.Single(t.Requests);
        await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync(new RequestOptions { MaxRetries = 4 }));
        Assert.Equal(6, t.Requests.Count);
        Assert.Throws<ArgumentOutOfRangeException>(() => new RequestOptions { MaxRetries = -1 });
    }

    [Fact]
    public async Task A_retry_after_over_60_seconds_is_not_waited_for()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(429, """{"name":"rate_limit_exceeded","message":"Quota."}""", new Dictionary<string, string> { ["retry-after"] = "61" }));
        var error = await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Equal(IsentErrorNames.RateLimitExceeded, error.Name);
        Assert.Single(t.Requests);
        Assert.Empty(t.Delays);
        Assert.Equal("61", error.Headers["retry-after"]);
    }

    [Fact]
    public async Task Without_retry_after_the_backoff_is_full_jitter_doubling_from_half_a_second_capped_at_8_seconds()
    {
        var handler = new StubHandler();
        for (var i = 0; i < 6; i++)
        {
            handler.Respond(503, "x");
        }

        using var t = new TestClient(handler, maxRetries: 6);
        t.Client.Http.NextRandom = () => 0.999999;
        await t.Client.Domains.ListAsync();
        Assert.Equal(new[] { 499, 999, 1999, 3999, 7999, 7999 }, t.Delays.Select(d => (int)d.TotalMilliseconds));

        t.Client.Http.NextRandom = () => 0;
        Assert.Equal(TimeSpan.Zero, t.Client.Http.Backoff(3));
    }

    [Fact]
    public async Task Max_retries_zero_turns_retries_off()
    {
        using var t = new TestClient(new StubHandler().Respond(503, "x"), maxRetries: 0);
        await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.ListAsync());
        Assert.Single(t.Requests);
    }
}

public class IdempotencyTests
{
    private static readonly Regex UuidV7Pattern = new("^[0-9a-f]{8}-[0-9a-f]{4}-7[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$");

    [Fact]
    public async Task The_three_idempotent_operations_get_a_uuid_v7_key_and_others_none()
    {
        using var t = new TestClient();
        await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" });
        await t.Client.Emails.BatchAsync(new[] { new BatchEmailRequest { To = "a@b.c" } });
        await t.Client.Events.SendAsync(new SendEventRequest { Event = "x.y" });
        await t.Client.Broadcasts.SendAsync("bc_1");
        await t.Client.Contacts.CreateAsync(new CreateContactRequest { Email = "a@b.c" });
        for (var i = 0; i < 3; i++)
        {
            Assert.Matches(UuidV7Pattern, t.Requests[i].Header("Idempotency-Key"));
        }

        Assert.Equal(3, t.Requests.Take(3).Select(r => r.Header("Idempotency-Key")).Distinct().Count());
        Assert.Null(t.Requests[3].Header("Idempotency-Key"));
        Assert.Null(t.Requests[4].Header("Idempotency-Key"));
    }

    [Fact]
    public async Task A_callers_key_is_sent_once_as_given()
    {
        using var t = new TestClient();
        await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" }, new RequestOptions { IdempotencyKey = "order-42" });
        await t.Client.Events.SendAsync(new SendEventRequest { Event = "x.y" }, new RequestOptions { Headers = new Dictionary<string, string> { ["idempotency-key"] = "evt-1" } });
        await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" }, new RequestOptions
        {
            IdempotencyKey = "option-wins",
            Headers = new Dictionary<string, string> { ["Idempotency-Key"] = "header-loses" },
        });
        Assert.Equal("order-42", t.Requests[0].Header("Idempotency-Key"));
        Assert.Equal("evt-1", t.Requests[1].Header("Idempotency-Key"));
        Assert.Equal("option-wins", t.Requests[2].Header("Idempotency-Key"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_key_counts_as_none_so_retries_still_carry_one(string blank)
    {
        using var t = new TestClient(new StubHandler().Respond(503, "x").Respond(200, """{"id":"em_1"}"""));
        await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" }, new RequestOptions
        {
            IdempotencyKey = blank,
            Headers = new Dictionary<string, string> { ["Idempotency-Key"] = blank },
        });
        Assert.Equal(2, t.Requests.Count);
        Assert.Matches(UuidV7Pattern, t.Requests[0].Header("Idempotency-Key"));
        Assert.Equal(t.Requests[0].Header("Idempotency-Key"), t.Requests[1].Header("Idempotency-Key"));
    }

    public static TheoryData<string> IdempotentOperations => new() { "emails.send", "emails.batch", "events.send" };

    private static Task SendIdempotent(IsentClient client, string operation, RequestOptions? options = null) => operation switch
    {
        "emails.send" => client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" }, options),
        "emails.batch" => client.Emails.BatchAsync(new[] { new BatchEmailRequest { To = "a@b.c" } }, options),
        _ => client.Events.SendAsync(new SendEventRequest { Event = "x.y" }, options),
    };

    [Theory]
    [MemberData(nameof(IdempotentOperations))]
    public async Task A_client_wide_default_idempotency_key_is_never_used_by_the_idempotent_operations(string operation)
    {
        using var t = new TestClient(configure: o => o.DefaultHeaders["Idempotency-Key"] = "fixed");
        await SendIdempotent(t.Client, operation);
        await SendIdempotent(t.Client, operation);
        await SendIdempotent(t.Client, operation, new RequestOptions { Headers = new Dictionary<string, string> { ["Idempotency-Key"] = "per-call-header" } });
        await SendIdempotent(t.Client, operation, new RequestOptions { IdempotencyKey = "per-call-option" });
        await SendIdempotent(t.Client, operation, new RequestOptions { IdempotencyKey = " ", Headers = new Dictionary<string, string> { ["Idempotency-Key"] = "" } });

        // The recorder joins repeated headers with ", ", so an exact match also proves the key went out once.
        Assert.Matches(UuidV7Pattern, t.Requests[0].Header("Idempotency-Key"));
        Assert.Matches(UuidV7Pattern, t.Requests[1].Header("Idempotency-Key"));
        Assert.NotEqual(t.Requests[0].Header("Idempotency-Key"), t.Requests[1].Header("Idempotency-Key"));
        Assert.Equal("per-call-header", t.Requests[2].Header("Idempotency-Key"));
        Assert.Equal("per-call-option", t.Requests[3].Header("Idempotency-Key"));
        Assert.Matches(UuidV7Pattern, t.Requests[4].Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Other_operations_never_send_a_client_wide_idempotency_key()
    {
        using var t = new TestClient(configure: o =>
        {
            o.DefaultHeaders["idempotency-key"] = "fixed";
            o.DefaultHeaders["X-App"] = "shop";
        });
        await t.Client.Contacts.CreateAsync(new CreateContactRequest { Email = "a@b.c" });
        await t.Client.Domains.CreateAsync(new CreateDomainRequest { Name = "a.com" });
        await t.Client.Domains.ListAsync();
        Assert.All(t.Requests, r => Assert.Null(r.Header("Idempotency-Key")));
        Assert.All(t.Requests, r => Assert.Equal("shop", r.Header("X-App")));
    }

    [Fact]
    public async Task The_key_option_is_ignored_on_other_operations()
    {
        using var t = new TestClient(new StubHandler().Respond(503, "x"));
        await Assert.ThrowsAsync<IsentException>(() => t.Client.Domains.CreateAsync(new CreateDomainRequest { Name = "a.com" }, new RequestOptions { IdempotencyKey = "k" }));
        Assert.Null(t.Requests[0].Header("Idempotency-Key"));
        Assert.Single(t.Requests);
    }

    [Fact]
    public void Uuid_v7_has_the_timestamp_first()
    {
        var id = UuidV7.NewId(0x0123456789AB);
        Assert.StartsWith("01234567-89ab-7", id, StringComparison.Ordinal);
        Assert.Matches(UuidV7Pattern, id);
        Assert.NotEqual(UuidV7.NewId(), UuidV7.NewId());
    }
}

public class ResponseTests
{
    [Fact]
    public async Task Results_carry_the_status_and_headers()
    {
        using var t = new TestClient(new StubHandler().Respond(200, """{"id":"em_1"}""", new Dictionary<string, string>
        {
            ["idempotent-replayed"] = "true",
            ["ratelimit-limit"] = "10",
            ["ratelimit-remaining"] = "9",
            ["ratelimit-reset"] = "1",
            ["x-request-id"] = "req_9",
        }));
        var sent = await t.Client.Emails.SendAsync(new SendEmailRequest { To = "a@b.c" });
        var response = Assert.IsType<IsentResponse>(sent.Response);
        Assert.Equal(200, response.StatusCode);
        Assert.True(response.IdempotentReplayed);
        Assert.Equal(new RateLimit(10, 9, 1), response.RateLimit);
        Assert.Equal("req_9", response.RequestId);
        Assert.Equal("10", response.Header("RateLimit-Limit"));
        Assert.Equal("application/json; charset=utf-8", response.Headers["content-type"]);
    }

    [Fact]
    public async Task Missing_headers_read_as_null_and_false()
    {
        using var t = new TestClient();
        var list = await t.Client.Domains.ListAsync();
        Assert.False(list.Response!.IdempotentReplayed);
        Assert.Equal(new RateLimit(null, null, null), list.Response.RateLimit);
        Assert.Null(list.Response.RequestId);
    }

    [Fact]
    public async Task Response_metadata_takes_no_part_in_equality_or_ToString()
    {
        using var t = new TestClient(new StubHandler()
            .Respond(200, """{"id":"em_1"}""", new Dictionary<string, string> { ["x-request-id"] = "a" })
            .Respond(200, """{"id":"em_1"}""", new Dictionary<string, string> { ["x-request-id"] = "b" }));
        var first = await t.Client.Emails.GetAsync("em_1");
        var second = await t.Client.Emails.GetAsync("em_1");
        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.DoesNotContain("Response", first.ToString(), StringComparison.Ordinal);
        Assert.NotEqual(first, first with { Id = "em_2" });
    }
}

/// <summary>Sets an environment variable for one test (tests that use it are in one collection, run serially).</summary>
internal sealed class EnvironmentVariable : IDisposable
{
    private readonly string _name;
    private readonly string? _previous;

    public EnvironmentVariable(string name, string? value)
    {
        _name = name;
        _previous = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(_name, _previous);
}
