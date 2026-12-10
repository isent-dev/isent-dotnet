using System;
using System.Net.Http;
using System.Threading;
using Isent;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers isent with an <see cref="IServiceCollection"/>.</summary>
public static class IsentServiceCollectionExtensions
{
    /// <summary>The configuration section the options are read from: <c>"Isent"</c>.</summary>
    public const string ConfigurationSection = "Isent";

    /// <summary>The name of the <c>IHttpClientFactory</c> client the <see cref="IsentClient"/> sends with: <c>"Isent"</c>.</summary>
    public const string HttpClientName = "Isent";

    /// <summary>
    /// Registers <see cref="IsentClient"/> as a typed client of <c>IHttpClientFactory</c>, with
    /// <see cref="IsentClientOptions"/> bound from the <c>"Isent"</c> configuration section (when an
    /// <see cref="IConfiguration"/> is registered) and then <paramref name="configure"/>:
    /// <code>
    /// builder.Services.AddIsent(o => o.ApiKey = builder.Configuration["Isent:ApiKey"]);
    /// </code>
    /// Inject <see cref="IsentClient"/> where you need it (it is transient, like every typed client: do not keep it
    /// in a singleton). The client times each attempt itself, so the <see cref="HttpClient.Timeout"/> of the
    /// factory's client is turned off, and the primary handler does not follow redirects.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the options after configuration binding; null for none.</param>
    /// <returns>The <see cref="IHttpClientBuilder"/>, to add handlers or resilience.</returns>
    public static IHttpClientBuilder AddIsent(this IServiceCollection services, Action<IsentClientOptions>? configure = null)
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.AddOptions<IsentClientOptions>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<IsentClientOptions>, BindIsentConfiguration>());
        if (configure is not null)
        {
            services.Configure(configure);
        }

        return services
            .AddHttpClient(HttpClientName, http => http.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler((handler, _) => ConfigurePrimaryHandler(handler))
            .AddTypedClient((http, provider) => new IsentClient(http, provider.GetRequiredService<IOptions<IsentClientOptions>>().Value));
    }

    // The API does not redirect or use cookies, and attachment downloads share the transport.
    private static void ConfigurePrimaryHandler(HttpMessageHandler handler)
    {
        switch (handler)
        {
            case HttpClientHandler client:
                client.AllowAutoRedirect = false;
                client.UseCookies = false;
                break;
#if NET5_0_OR_GREATER
            case SocketsHttpHandler sockets:
                sockets.AllowAutoRedirect = false;
                sockets.UseCookies = false;
                break;
#endif
        }
    }

    /// <summary>
    /// Registers a singleton <see cref="WebhookVerifier"/> for your endpoint's signing secret, with
    /// <see cref="IsentWebhookOptions"/> bound from the <c>"Isent:Webhooks"</c> configuration section (when an
    /// <see cref="IConfiguration"/> is registered) and then <paramref name="configure"/>.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configure">Changes the options after configuration binding; null for none.</param>
    /// <returns>The services.</returns>
    public static IServiceCollection AddIsentWebhooks(this IServiceCollection services, Action<IsentWebhookOptions>? configure = null)
    {
        if (services is null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        services.AddOptions<IsentWebhookOptions>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IConfigureOptions<IsentWebhookOptions>, BindIsentWebhookConfiguration>());
        if (configure is not null)
        {
            services.Configure(configure);
        }

        services.TryAddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<IsentWebhookOptions>>().Value;
            if (string.IsNullOrWhiteSpace(options.Secret))
            {
                throw new InvalidOperationException("Set the webhook signing secret: \"Isent:Webhooks:Secret\" in configuration, or AddIsentWebhooks(o => o.Secret = ...).");
            }

            return new WebhookVerifier(options.Secret!, options.Tolerance);
        });
        return services;
    }

    private sealed class BindIsentConfiguration : IConfigureOptions<IsentClientOptions>
    {
        private readonly IConfiguration? _configuration;

        public BindIsentConfiguration(IServiceProvider provider)
        {
            _configuration = provider.GetService<IConfiguration>();
        }

        public void Configure(IsentClientOptions options)
        {
            var section = _configuration?.GetSection(ConfigurationSection);
            if (section is null)
            {
                return;
            }

            section.Bind(options);
            // DefaultHeaders has no setter, so the binder fills it in place.
        }
    }

    private sealed class BindIsentWebhookConfiguration : IConfigureOptions<IsentWebhookOptions>
    {
        private readonly IConfiguration? _configuration;

        public BindIsentWebhookConfiguration(IServiceProvider provider)
        {
            _configuration = provider.GetService<IConfiguration>();
        }

        public void Configure(IsentWebhookOptions options) =>
            _configuration?.GetSection(ConfigurationSection + ":Webhooks").Bind(options);
    }
}
