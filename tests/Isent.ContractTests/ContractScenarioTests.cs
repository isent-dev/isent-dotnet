using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.ContractTests;

/// <summary>
/// Runs every scenario of tests/contract/scenarios.json against a Prism mock of the spec (see tests/contract/README.md).
/// Set ISENT_CONTRACT_URL to the mock (such as http://127.0.0.1:4010); without it the scenarios are skipped.
/// </summary>
public class ContractScenarioTests
{
    private static readonly string? MockUrl = Environment.GetEnvironmentVariable("ISENT_CONTRACT_URL");
    private static readonly JsonDocument Spec = Read("openapi", "isent.openapi.json");
    private static readonly JsonElement[] Scenarios = Read("tests", "contract", "scenarios.json").RootElement.GetProperty("scenarios").EnumerateArray().ToArray();

    private static readonly HashSet<string> ApiErrorNames = Spec.RootElement.GetProperty("components").GetProperty("schemas").GetProperty("ApiError")
        .GetProperty("properties").GetProperty("name").GetProperty("enum").EnumerateArray().Select(e => e.GetString()!).ToHashSet();

    // Scenario inputs are wire JSON; the request types read it with their own property names and converters.
    private static readonly JsonSerializerOptions Input = new() { NumberHandling = JsonNumberHandling.AllowReadingFromString };

    public static TheoryData<string> ScenarioNames()
    {
        var data = new TheoryData<string>();
        foreach (var scenario in Scenarios)
        {
            data.Add(scenario.GetProperty("name").GetString()!);
        }

        return data;
    }

    [Fact]
    public void Every_scenario_runs()
    {
        // At least the scenarios this runner was written against; new ones run as they are added.
        Assert.True(Scenarios.Length >= 72, $"{Scenarios.Length} scenarios");
        Assert.Equal(Scenarios.Length, Scenarios.Select(s => s.GetProperty("name").GetString()).Distinct().Count());
    }

    [Theory]
    [MemberData(nameof(ScenarioNames))]
    public async Task Scenario(string name)
    {
        if (string.IsNullOrEmpty(MockUrl))
        {
            Assert.Skip("Set ISENT_CONTRACT_URL to a Prism mock of the spec to run the contract scenarios.");
        }

        var scenario = Scenarios.Single(s => s.GetProperty("name").GetString() == name);
        var want = scenario.GetProperty("expect");
        var options = scenario.TryGetProperty("options", out var o) ? o : default;
        var recorder = new Recorder(new HttpClientHandler());
        using var http = new HttpClient(recorder);
        using var client = new IsentClient(http, new IsentClientOptions
        {
            ApiKey = "is_test_contract",
            BaseUrl = MockUrl,
            MaxRetries = options.ValueKind == JsonValueKind.Object && options.TryGetProperty("max_retries", out var retries) ? retries.GetInt32() : 0,
        });
        var exchanges = recorder.Exchanges;

        if (scenario.TryGetProperty("paginate", out var paginate))
        {
            var pages = paginate.GetProperty("pages").GetInt32();
            var ids = new List<string>();
            var items = (IAsyncEnumerable<object>)Call(client, scenario, iterate: true);
            await foreach (var item in items.WithCancellation(TestContext.Current.CancellationToken))
            {
                ids.Add((string)item.GetType().GetProperty("Id")!.GetValue(item)!);
                if (exchanges.Count >= pages)
                {
                    break;
                }
            }

            Assert.Equal(Int(want, "attempts") ?? pages, exchanges.Count);
            var limit = scenario.GetProperty("query").GetProperty("limit").ToString();
            for (var i = 0; i < exchanges.Count; i++)
            {
                Assert.Equal(Int(want, "status"), exchanges[i].Status);
                Assert.Equal(limit, exchanges[i].Query("limit"));
                if (i > 0)
                {
                    Assert.Equal(ids[^1], exchanges[i].Query("after"));
                }
            }

            return;
        }

        if (want.TryGetProperty("rejected", out var rejected) && rejected.GetBoolean())
        {
            // The SDK refuses the call with its own argument error and sends nothing.
            var refused = await Record.ExceptionAsync(async () => await (Task)Call(client, scenario, iterate: false));
            if (refused is System.Reflection.TargetInvocationException { InnerException: { } inner })
            {
                refused = inner;
            }

            Assert.IsAssignableFrom<ArgumentException>(refused);
            Assert.Empty(exchanges);
            return;
        }

        object? result = null;
        IsentException? error = null;
        try
        {
            var task = (Task)Call(client, scenario, iterate: false);
            await task;
            result = task.GetType().GetProperty("Result")!.GetValue(task);
        }
        catch (IsentException e)
        {
            error = e;
        }

        var final = Assert.IsType<Exchange>(exchanges.LastOrDefault(), exactMatch: true);
        Assert.Equal(Int(want, "status"), final.Status);
        Assert.Equal(Int(want, "attempts") ?? 1, exchanges.Count);

        IReadOnlyDictionary<string, string> responseHeaders;
        if (want.TryGetProperty("error", out var wantError))
        {
            Assert.NotNull(error);
            var errorName = wantError.GetProperty("name").GetString();
            if (errorName == "$api_error")
            {
                Assert.Contains(error!.Name, ApiErrorNames);
            }
            else
            {
                Assert.Equal(errorName, error!.Name);
            }

            if (Int(wantError, "status_code") is { } statusCode)
            {
                Assert.Equal(statusCode, error.StatusCode);
            }

            responseHeaders = error.Headers;
        }
        else
        {
            Assert.True(error is null, error?.ToString());
            var model = Assert.IsAssignableFrom<IsentModel>(result);
            responseHeaders = model.Response!.Headers;
            if (want.TryGetProperty("data_keys", out var keys))
            {
                var body = JsonNode.Parse(final.ResponseBody!)!.AsObject();
                var wireNames = model.GetType().GetProperties().Select(p => p.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name).ToHashSet();
                foreach (var key in keys.EnumerateArray().Select(k => k.GetString()!))
                {
                    Assert.True(body.ContainsKey(key), $"the response has {key}");
                    Assert.True(wireNames.Contains(key), $"{model.GetType().Name} has a property for {key}");
                }
            }
        }

        if (want.TryGetProperty("request_headers", out var requestHeaders))
        {
            Matches(requestHeaders, final.RequestHeaders);
        }

        if (want.TryGetProperty("request_body", out var requestBody))
        {
            Assert.NotNull(final.RequestBody);
            var expected = JsonNode.Parse(requestBody.GetRawText());
            var actual = JsonNode.Parse(final.RequestBody!);
            Assert.True(JsonNode.DeepEquals(expected, actual), $"Expected body {expected?.ToJsonString()}\nbut sent      {actual?.ToJsonString()}");
        }

        if (want.TryGetProperty("response_headers", out var wantResponseHeaders))
        {
            Matches(wantResponseHeaders, responseHeaders);
        }

        if (exchanges.Count > 1)
        {
            Assert.Single(exchanges.Select(e => e.RequestHeaders.TryGetValue("idempotency-key", out var key) ? key : null).Distinct());
        }
    }

    /// <summary>Calls the method of the scenario's operation: path parameters in spec order, then the body or query, then options.</summary>
    private static object Call(IsentClient client, JsonElement scenario, bool iterate)
    {
        var operationId = scenario.GetProperty("operation").GetString()!;
        var (path, op) = FindOperation(operationId);
        var parts = operationId.Split('.');
        object target = client;
        foreach (var part in parts[..^1])
        {
            target = target.GetType().GetProperty(Pascal(part))!.GetValue(target)!;
        }

        var methodName = iterate ? "ListAllAsync" : Pascal(parts[^1]) + "Async";
        var method = target.GetType().GetMethods()
            .Single(m => m.Name == methodName && m.GetParameters().Any(p => p.ParameterType == typeof(RequestOptions)));

        var pathValues = new Queue<string>(Regex.Matches(path, @"\{([^}]+)\}").Select(m =>
            scenario.GetProperty("path").GetProperty(m.Groups[1].Value).GetString()!));
        var input = op.TryGetProperty("requestBody", out _)
            ? (scenario.TryGetProperty("body", out var body) ? body : (JsonElement?)null)
            : (scenario.TryGetProperty("query", out var query) ? query : (JsonElement?)null);
        var scenarioOptions = scenario.TryGetProperty("options", out var o) ? o : default;

        var args = method.GetParameters().Select(p =>
        {
            if (p.ParameterType == typeof(CancellationToken))
            {
                return (object?)TestContext.Current.CancellationToken;
            }

            if (p.ParameterType == typeof(RequestOptions))
            {
                return RequestOptionsOf(scenarioOptions);
            }

            if (p.ParameterType == typeof(string))
            {
                return pathValues.Dequeue();
            }

            return input is { } json ? JsonSerializer.Deserialize(json.GetRawText(), p.ParameterType, Input) : null;
        }).ToArray();
        Assert.Empty(pathValues);
        return method.Invoke(target, args)!;
    }

    private static RequestOptions? RequestOptionsOf(JsonElement options)
    {
        if (options.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        return new RequestOptions
        {
            IdempotencyKey = options.TryGetProperty("idempotency_key", out var key) ? key.GetString() : null,
            Headers = options.TryGetProperty("headers", out var headers)
                ? headers.EnumerateObject().ToDictionary(h => h.Name, h => h.Value.GetString()!)
                : null,
        };
    }

    private static void Matches(JsonElement expected, IReadOnlyDictionary<string, string> actual)
    {
        var lower = actual.ToDictionary(h => h.Key.ToLowerInvariant(), h => h.Value);
        foreach (var header in expected.EnumerateObject())
        {
            var value = header.Value.GetString();
            lower.TryGetValue(header.Name.ToLowerInvariant(), out var got);
            switch (value)
            {
                case "$present":
                    Assert.True(got is not null, $"{header.Name} is present");
                    break;
                case "$absent":
                    Assert.True(got is null, $"{header.Name} is absent, but is {got}");
                    break;
                default:
                    Assert.Equal(value, got);
                    break;
            }
        }
    }

    private static (string Path, JsonElement Op) FindOperation(string operationId)
    {
        foreach (var path in Spec.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject())
            {
                if (method.Value.ValueKind == JsonValueKind.Object && method.Value.TryGetProperty("operationId", out var id) && id.GetString() == operationId)
                {
                    return (path.Name, method.Value);
                }
            }
        }

        throw new InvalidOperationException($"No operation {operationId} in the spec.");
    }

    private static int? Int(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? value.GetInt32() : null;

    private static string Pascal(string camel) => char.ToUpperInvariant(camel[0]) + camel[1..];

    private static JsonDocument Read(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var file = Path.Combine(new[] { dir.FullName }.Concat(parts).ToArray());
            if (File.Exists(file))
            {
                return JsonDocument.Parse(File.ReadAllText(file));
            }
        }

        throw new FileNotFoundException(string.Join('/', parts));
    }
}

/// <summary>One request and its response as they went over the wire.</summary>
internal sealed record Exchange(Uri Uri, IReadOnlyDictionary<string, string> RequestHeaders, string? RequestBody, int Status, string? ResponseBody)
{
    public string? Query(string name) =>
        Uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .Where(pair => Uri.UnescapeDataString(pair[0]) == name)
            .Select(pair => Uri.UnescapeDataString(pair.Length > 1 ? pair[1] : ""))
            .FirstOrDefault();
}

/// <summary>Records each exchange, then hands the request on.</summary>
internal sealed class Recorder : DelegatingHandler
{
    public Recorder(HttpMessageHandler inner)
        : base(inner)
    {
    }

    public List<Exchange> Exchanges { get; } = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = request.Headers.ToDictionary(h => h.Key.ToLowerInvariant(), h => string.Join(", ", h.Value));
        string? body = null;
        if (request.Content is not null)
        {
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key.ToLowerInvariant()] = string.Join(", ", header.Value);
            }

            body = await request.Content.ReadAsStringAsync(cancellationToken);
        }

        var response = await base.SendAsync(request, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        Exchanges.Add(new Exchange(request.RequestUri!, headers, body, (int)response.StatusCode, responseBody));
        return response;
    }
}
