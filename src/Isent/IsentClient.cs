using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using Isent.Internal;

namespace Isent;

/// <summary>
/// The isent API client. Create one and reuse it: it is thread-safe and keeps its connections.
/// <code>
/// var isent = new IsentClient("is_live_...");
/// var sent = await isent.Emails.SendAsync(new SendEmailRequest
/// {
///     From = "Acme &lt;hello@mail.acme.com&gt;",
///     To = "amira@example.com",
///     Subject = "Welcome",
///     Html = "&lt;p&gt;Hi&lt;/p&gt;",
/// }, cancellationToken);
/// </code>
/// Every method throws an <see cref="IsentException"/> when the API or the client fails, and an
/// <see cref="OperationCanceledException"/> when your <see cref="System.Threading.CancellationToken"/> is canceled.
/// </summary>
public sealed class IsentClient : IDisposable
{
    /// <summary>
    /// This SDK's version, sent in the <c>User-Agent</c> as <c>isent-dotnet/&lt;version&gt;</c>: the package version, read
    /// from the assembly so that it always matches the release.
    /// </summary>
    public static string Version { get; } = ReadVersion();

    private readonly IsentHttp _http;

    /// <summary>A client with its own connection pool.</summary>
    /// <param name="apiKey">An <c>is_live_</c> or <c>is_test_</c> key; default the <c>ISENT_API_KEY</c> environment variable.</param>
    /// <exception cref="IsentException">No API key (name <c>missing_api_key</c>).</exception>
    public IsentClient(string? apiKey = null)
        : this(new IsentClientOptions { ApiKey = apiKey })
    {
    }

    /// <summary>A client with its own connection pool.</summary>
    /// <param name="options">The settings.</param>
    /// <exception cref="IsentException">No API key (name <c>missing_api_key</c>).</exception>
    public IsentClient(IsentClientOptions options)
        : this(CreateHttpClient(options), ownsHttpClient: true, options)
    {
    }

    /// <summary>
    /// A client on your <see cref="HttpClient"/>, such as one from <c>IHttpClientFactory</c> (the
    /// Isent.Extensions.DependencyInjection package does this for you). The client does not dispose it, and times each
    /// attempt itself: a shorter <see cref="HttpClient.Timeout"/> also ends an attempt. Its handler must not follow
    /// redirects or share cookies (<c>AllowAutoRedirect = false</c>, <c>UseCookies = false</c>) and
    /// <see cref="HttpClient.DefaultRequestHeaders"/> should carry no credentials, because the same transport fetches
    /// third-party <see cref="Attachment.FromUrl"/> URLs: a response reached through an auto-redirect is an error
    /// (<c>unknown_error</c>, or <c>invalid_attachment</c> for a download).
    /// </summary>
    /// <param name="httpClient">The HTTP client to send with.</param>
    /// <param name="options">The settings; default ones when null.</param>
    /// <exception cref="IsentException">No API key (name <c>missing_api_key</c>).</exception>
    public IsentClient(HttpClient httpClient, IsentClientOptions? options = null)
        : this(httpClient ?? throw new ArgumentNullException(nameof(httpClient)), ownsHttpClient: false, options ?? new IsentClientOptions())
    {
    }

    internal IsentClient(HttpClient httpClient, bool ownsHttpClient, IsentClientOptions options)
    {
        try
        {
            if (options.ApiKey is not null)
            {
                IsentHttp.ValidateHeaderValue(options.ApiKey, "Authorization", nameof(options));
            }

            var envApiKey = Environment.GetEnvironmentVariable("ISENT_API_KEY");
            if (NonBlank(options.ApiKey) is null && envApiKey is not null)
            {
                IsentHttp.ValidateHeaderValue(envApiKey, "Authorization", "ISENT_API_KEY");
            }

            var apiKey = NonBlank(options.ApiKey) ?? NonBlank(envApiKey);
            if (apiKey is null)
            {
                throw new IsentException(
                    IsentErrorNames.MissingApiKey,
                    "Missing API key. Pass it to new IsentClient(apiKey), set IsentClientOptions.ApiKey (\"Isent:ApiKey\" in configuration) or the ISENT_API_KEY environment variable.");
            }

            if (options.Timeout <= TimeSpan.Zero && options.Timeout != System.Threading.Timeout.InfiniteTimeSpan)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "Timeout must be positive, or Timeout.InfiniteTimeSpan.");
            }

            if (options.MaxRetries < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(options), "MaxRetries must not be negative.");
            }

            var baseUrl = (NonBlank(options.BaseUrl) ?? NonBlank(Environment.GetEnvironmentVariable("ISENT_BASE_URL")) ?? IsentClientOptions.DefaultBaseUrl).TrimEnd('/');
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
            {
                throw new ArgumentException($"The base URL {baseUrl} is not an absolute URL.", nameof(options));
            }

            var headers = new Dictionary<string, string>(options.DefaultHeaders, StringComparer.OrdinalIgnoreCase);
            _http = new IsentHttp(httpClient, ownsHttpClient, apiKey, baseUrl, options.Timeout, options.MaxRetries, headers);
        }
        catch
        {
            if (ownsHttpClient)
            {
                httpClient.Dispose();
            }

            throw;
        }

        Emails = new EmailsResource(_http);
        ReceivedEmails = new ReceivedEmailsResource(_http);
        Domains = new DomainsResource(_http);
        ApiKeys = new ApiKeysResource(_http);
        Contacts = new ContactsResource(_http);
        Segments = new SegmentsResource(_http);
        Topics = new TopicsResource(_http);
        Broadcasts = new BroadcastsResource(_http);
        Templates = new TemplatesResource(_http);
        Events = new EventsResource(_http);
        Webhooks = new WebhooksResource(_http);
        Suppressions = new SuppressionsResource(_http);
    }

    /// <summary>Send and manage emails.</summary>
    public EmailsResource Emails { get; }

    /// <summary>Received email and attachments.</summary>
    public ReceivedEmailsResource ReceivedEmails { get; }

    /// <summary>Sending domains.</summary>
    public DomainsResource Domains { get; }

    /// <summary>API keys.</summary>
    public ApiKeysResource ApiKeys { get; }

    /// <summary>Contacts and their topic subscriptions.</summary>
    public ContactsResource Contacts { get; }

    /// <summary>Segments of contacts.</summary>
    public SegmentsResource Segments { get; }

    /// <summary>Subscription topics.</summary>
    public TopicsResource Topics { get; }

    /// <summary>Broadcasts.</summary>
    public BroadcastsResource Broadcasts { get; }

    /// <summary>Email templates.</summary>
    public TemplatesResource Templates { get; }

    /// <summary>Automation events.</summary>
    public EventsResource Events { get; }

    /// <summary>Webhook endpoints, their deliveries, and webhook verification.</summary>
    public WebhooksResource Webhooks { get; }

    /// <summary>Suppressed addresses.</summary>
    public SuppressionsResource Suppressions { get; }

    /// <summary>The base URL requests go to.</summary>
    public string BaseUrl => _http.BaseUrl;

    internal IsentHttp Http => _http;

    /// <summary>Releases the client's own connection pool; an <see cref="HttpClient"/> you passed in is left alone.</summary>
    public void Dispose() => _http.Dispose();

    private static HttpClient CreateHttpClient(IsentClientOptions options)
    {
        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        return new(CreateHandler(), disposeHandler: true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    }

    /// <summary>
    /// The client's own handler. Redirects are not followed: the API does not redirect, and a redirect would send the
    /// request somewhere else (attachment downloads follow theirs themselves).
    /// </summary>
    internal static HttpMessageHandler CreateHandler()
    {
#if NET5_0_OR_GREATER
        // Pooled connections are renewed so DNS changes are picked up; cookies and auto-redirects are disabled.
        return new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5), AllowAutoRedirect = false, UseCookies = false };
#else
        return new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
#endif
    }

    private static string ReadVersion()
    {
        var assembly = typeof(IsentClient).Assembly;
        return VersionOf(
            assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            assembly.GetName().Version);
    }

    /// <summary>The informational version (the package version) without its <c>+commit</c> suffix, else the assembly version.</summary>
    internal static string VersionOf(string? informational, Version? assemblyVersion)
    {
        if (string.IsNullOrWhiteSpace(informational))
        {
            return assemblyVersion?.ToString(3) ?? "0.0.0";
        }

        var plus = informational!.IndexOf('+');
        return plus < 0 ? informational : informational.Substring(0, plus);
    }

    private static string? NonBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
