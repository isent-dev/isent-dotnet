using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Isent.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public async Task AddIsent_binds_the_Isent_section_then_applies_configure_and_sends_through_the_factory()
    {
        var stub = new StubHandler();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Isent:ApiKey"] = "is_test_from_config",
            ["Isent:BaseUrl"] = "https://config.test/v1",
            ["Isent:MaxRetries"] = "5",
            ["Isent:Timeout"] = "00:00:10",
            ["Isent:DefaultHeaders:X-Team"] = "growth",
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddIsent(o => o.MaxRetries = 1).ConfigurePrimaryHttpMessageHandler(() => stub);

        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptions<IsentClientOptions>>().Value;
        Assert.Equal(1, options.MaxRetries);
        Assert.Equal(TimeSpan.FromSeconds(10), options.Timeout);

        var client = provider.GetRequiredService<IsentClient>();
        Assert.Equal("https://config.test/v1", client.BaseUrl);
        await client.Domains.ListAsync();
        Assert.Equal("Bearer is_test_from_config", stub.Requests[0].Header("Authorization"));
        Assert.Equal("growth", stub.Requests[0].Header("X-Team"));
        Assert.Equal("https://config.test/v1/domains", stub.Requests[0].Uri.ToString());

        var http = provider.GetRequiredService<IHttpClientFactory>().CreateClient(IsentServiceCollectionExtensions.HttpClientName);
        Assert.Equal(Timeout.InfiniteTimeSpan, http.Timeout);
    }

    [Fact]
    public void AddIsent_turns_off_redirects_on_the_primary_handler()
    {
        var services = new ServiceCollection();
        services.AddIsent(o => o.ApiKey = "is_test_x");
        using var provider = services.BuildServiceProvider();
        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(IsentServiceCollectionExtensions.HttpClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        var (follows, usesCookies) = handler switch
        {
            HttpClientHandler client => (client.AllowAutoRedirect, client.UseCookies),
            SocketsHttpHandler sockets => (sockets.AllowAutoRedirect, sockets.UseCookies),
            _ => throw new InvalidOperationException(handler.GetType().FullName),
        };
        Assert.False(follows);
        Assert.False(usesCookies);
    }

    [Fact]
    public void AddIsent_works_without_configuration()
    {
        var services = new ServiceCollection();
        services.AddIsent(o => o.ApiKey = "is_test_x");
        using var provider = services.BuildServiceProvider();
        Assert.Equal("https://api.isent.dev/v1", provider.GetRequiredService<IsentClient>().BaseUrl);
    }

    [Fact]
    public void AddIsentWebhooks_registers_a_verifier_from_configuration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Isent:Webhooks:Secret"] = "whsec_aXNlbnQgdGVzdCB2ZWN0b3JzLCBub3QgYSByZWFsIHNlY3JldA==",
            ["Isent:Webhooks:Tolerance"] = "00:01:00",
        }).Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddIsentWebhooks();
        using var provider = services.BuildServiceProvider();
        var verifier = provider.GetRequiredService<WebhookVerifier>();
        Assert.Equal(TimeSpan.FromMinutes(1), verifier.Tolerance);
        Assert.Same(verifier, provider.GetRequiredService<WebhookVerifier>());
    }

    [Fact]
    public void AddIsentWebhooks_without_a_secret_fails_when_resolved()
    {
        var services = new ServiceCollection();
        services.AddIsentWebhooks();
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<WebhookVerifier>());
        Assert.Contains("Isent:Webhooks:Secret", error.Message, StringComparison.Ordinal);
    }
}
