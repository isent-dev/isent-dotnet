using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A sending domain.</summary>
public sealed record Domain : IsentModel
{
    /// <summary>Always <c>domain</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "domain";

    /// <summary>Unique id, starts with <c>dom_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The domain name, such as <c>mail.acme.com</c>.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary><c>not_started</c>, <c>pending</c>, <c>verified</c>, <c>temporary_failure</c> or <c>failed</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>The sending region, such as <c>us-east-1</c>.</summary>
    [JsonPropertyName("region")]
    public string Region { get; init; } = "";

    /// <summary>Whether the domain sends.</summary>
    [JsonPropertyName("sending")]
    public bool Sending { get; init; }

    /// <summary>Whether the domain receives.</summary>
    [JsonPropertyName("receiving")]
    public bool Receiving { get; init; }

    /// <summary>The DNS host, detected from the nameservers.</summary>
    [JsonPropertyName("dns_provider")]
    public string? DnsProvider { get; init; }

    /// <summary>Whether opens are tracked.</summary>
    [JsonPropertyName("open_tracking")]
    public bool OpenTracking { get; init; }

    /// <summary>Whether clicks are tracked.</summary>
    [JsonPropertyName("click_tracking")]
    public bool ClickTracking { get; init; }

    /// <summary><c>opportunistic</c> or <c>enforced</c>.</summary>
    [JsonPropertyName("tls")]
    public string Tls { get; init; } = "";

    /// <summary>The subdomain for branded tracking links.</summary>
    [JsonPropertyName("tracking_subdomain")]
    public string? TrackingSubdomain { get; init; }

    /// <summary>The MAIL FROM domain, such as <c>send.mail.acme.com</c>.</summary>
    [JsonPropertyName("return_path")]
    public string ReturnPath { get; init; } = "";

    /// <summary><c>shared</c> or <c>dedicated</c>.</summary>
    [JsonPropertyName("ip_pool")]
    public string IpPool { get; init; } = "";

    /// <summary>The dedicated IP the domain sends from, when <see cref="IpPool"/> is <c>dedicated</c>.</summary>
    [JsonPropertyName("dedicated_ip_id")]
    public string? DedicatedIpId { get; init; }

    /// <summary>When the domain was added.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When the DNS records were last checked.</summary>
    [JsonPropertyName("last_checked_at")]
    public DateTimeOffset? LastCheckedAt { get; init; }

    /// <summary>When the domain was verified.</summary>
    [JsonPropertyName("verified_at")]
    public DateTimeOffset? VerifiedAt { get; init; }

    /// <summary>The DNS records to publish; null in lists.</summary>
    [JsonPropertyName("records")]
    public IReadOnlyList<DnsRecord>? Records { get; init; }
}

/// <summary>A DNS record to publish for a domain, with its status.</summary>
public sealed record DnsRecord
{
    /// <summary>What the record is for: <c>ownership</c>, <c>dkim</c>, <c>spf</c>, <c>dmarc</c>, <c>receiving</c> or <c>tracking</c>.</summary>
    [JsonPropertyName("record")]
    public string Record { get; init; } = "";

    /// <summary><c>TXT</c>, <c>MX</c> or <c>CNAME</c>.</summary>
    [JsonPropertyName("type")]
    public string Type { get; init; } = "";

    /// <summary>The record's host name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The record's value.</summary>
    [JsonPropertyName("value")]
    public string Value { get; init; } = "";

    /// <summary>The MX priority; null for other types.</summary>
    [JsonPropertyName("priority")]
    public int? Priority { get; init; }

    /// <summary>The TTL, such as <c>Auto</c>.</summary>
    [JsonPropertyName("ttl")]
    public string Ttl { get; init; } = "";

    /// <summary><c>not_started</c>, <c>pending</c>, <c>verified</c>, <c>temporary_failure</c> or <c>failed</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>Whether the record is needed to send.</summary>
    [JsonPropertyName("required")]
    public bool Required { get; init; }
}

/// <summary>The parameters of <c>domains.create</c>.</summary>
public sealed record CreateDomainRequest
{
    /// <summary>The domain name, such as <c>mail.acme.com</c>.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>A sending region, such as <c>us-east-1</c>. Default: the first region isent sends from.</summary>
    [JsonPropertyName("region")]
    public string? Region { get; init; }

    /// <summary>The MAIL FROM subdomain; default <c>send</c>.</summary>
    [JsonPropertyName("return_path")]
    public string? ReturnPath { get; init; }

    /// <summary>Track opens.</summary>
    [JsonPropertyName("open_tracking")]
    public bool? OpenTracking { get; init; }

    /// <summary>Track clicks.</summary>
    [JsonPropertyName("click_tracking")]
    public bool? ClickTracking { get; init; }

    /// <summary><c>opportunistic</c> or <c>enforced</c>.</summary>
    [JsonPropertyName("tls")]
    public string? Tls { get; init; }

    /// <summary>The subdomain for branded open and click tracking links, such as <c>links</c>.</summary>
    [JsonPropertyName("tracking_subdomain")]
    public string? TrackingSubdomain { get; init; }

    /// <summary>Receive email on this domain.</summary>
    [JsonPropertyName("receiving")]
    public bool? Receiving { get; init; }
}

/// <summary>The parameters of <c>domains.update</c>. Properties left unset are not changed.</summary>
public sealed record UpdateDomainRequest
{
    /// <summary>Track opens.</summary>
    [JsonPropertyName("open_tracking")]
    public bool? OpenTracking { get; init; }

    /// <summary>Track clicks.</summary>
    [JsonPropertyName("click_tracking")]
    public bool? ClickTracking { get; init; }

    /// <summary><c>opportunistic</c> or <c>enforced</c>.</summary>
    [JsonPropertyName("tls")]
    public string? Tls { get; init; }

    /// <summary>
    /// The subdomain for branded open and click tracking links, such as <c>links</c>; set to null to remove it.
    /// </summary>
    [JsonPropertyName("tracking_subdomain")]
    public Optional<string?> TrackingSubdomain { get; init; }

    /// <summary>Send from this domain.</summary>
    [JsonPropertyName("sending")]
    public bool? Sending { get; init; }

    /// <summary>Receive email on this domain.</summary>
    [JsonPropertyName("receiving")]
    public bool? Receiving { get; init; }

    /// <summary>Send from the <c>shared</c> pool or the team's <c>dedicated</c> IP in the domain's region.</summary>
    [JsonPropertyName("ip_pool")]
    public string? IpPool { get; init; }

    /// <summary>A dedicated IP of this team in the domain's region; set to null to clear it.</summary>
    [JsonPropertyName("dedicated_ip_id")]
    public Optional<string?> DedicatedIpId { get; init; }
}
