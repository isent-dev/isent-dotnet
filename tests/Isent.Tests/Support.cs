using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.Tests;

/// <summary>A request as it went over the wire.</summary>
internal sealed record Recorded(HttpMethod Method, Uri Uri, IReadOnlyDictionary<string, string> Headers, string? Body)
{
    public string PathAndQuery => Uri.PathAndQuery;

    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;

    public JsonNode? Json => Body is null ? null : JsonNode.Parse(Body);
}

/// <summary>An HTTP handler that records requests and answers from a queue (200 <c>{}</c> when it runs out).</summary>
internal sealed class StubHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _answers = new();

    public List<Recorded> Requests { get; } = new();

    public StubHandler Respond(int status, string? body = "{}", IDictionary<string, string>? headers = null)
    {
        _answers.Enqueue((_, _) => Task.FromResult(Response(status, body, headers)));
        return this;
    }

    public StubHandler Respond(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        _answers.Enqueue(answer);
        return this;
    }

    public StubHandler Throw(Exception exception)
    {
        _answers.Enqueue((_, _) => Task.FromException<HttpResponseMessage>(exception));
        return this;
    }

    public static HttpResponseMessage Response(int status, string? body = "{}", IDictionary<string, string>? headers = null)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status);
        if (body is not null)
        {
            response.Content = new StringContent(body, Encoding.UTF8, "application/json");
        }

        foreach (var header in headers ?? new Dictionary<string, string>())
        {
            if (!response.Headers.TryAddWithoutValidation(header.Key, header.Value))
            {
                response.Content ??= new ByteArrayContent(Array.Empty<byte>());
                response.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return response;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
        {
            headers[header.Key] = string.Join(", ", header.Value);
        }

        string? body = null;
        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key] = string.Join(", ", header.Value);
            }

            body = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        Requests.Add(new Recorded(request.Method, request.RequestUri!, headers, body));
        var answer = _answers.Count > 0 ? _answers.Dequeue() : (_, _) => Task.FromResult(Response(200));
        return await answer(request, cancellationToken);
    }
}

/// <summary>A client on a stub, with waits recorded instead of slept.</summary>
internal sealed class TestClient : IDisposable
{
    public TestClient(StubHandler? handler = null, int maxRetries = 2, TimeSpan? timeout = null, Action<IsentClientOptions>? configure = null)
    {
        Handler = handler ?? new StubHandler();
        var options = new IsentClientOptions { ApiKey = "is_test_key", BaseUrl = "https://api.test/v1", MaxRetries = maxRetries };
        if (timeout is { } t)
        {
            options.Timeout = t;
        }

        configure?.Invoke(options);
        HttpClient = new HttpClient(Handler);
        Client = new IsentClient(HttpClient, options);
        Client.Http.Delay = (delay, _) =>
        {
            Delays.Add(delay);
            return Task.CompletedTask;
        };
        Client.Http.NextRandom = () => 0.5;
    }

    public StubHandler Handler { get; }

    public HttpClient HttpClient { get; }

    public IsentClient Client { get; }

    public List<TimeSpan> Delays { get; } = new();

    public List<Recorded> Requests => Handler.Requests;

    public void Dispose()
    {
        Client.Dispose();
        HttpClient.Dispose();
    }
}

internal static class Repo
{
    private static readonly Lazy<string> RootPath = new(() =>
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "openapi", "isent.openapi.json")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root (openapi/isent.openapi.json).");
    });

    public static string Root => RootPath.Value;

    public static JsonDocument Spec() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "openapi", "isent.openapi.json")));

    public static JsonDocument Read(params string[] parts) => JsonDocument.Parse(File.ReadAllText(Path.Combine(new[] { Root }.Concat(parts).ToArray())));
}

internal static class JsonAssert
{
    public static void Equal(string expected, string? actual)
    {
        Assert.NotNull(actual);
        var want = JsonNode.Parse(expected);
        var got = JsonNode.Parse(actual!);
        Assert.True(JsonNode.DeepEquals(want, got), $"Expected {want?.ToJsonString()}\nbut got  {got?.ToJsonString()}");
    }
}
