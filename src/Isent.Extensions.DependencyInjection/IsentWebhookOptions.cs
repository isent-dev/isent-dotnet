using System;
using Isent;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>The settings of the <see cref="WebhookVerifier"/> that <c>AddIsentWebhooks</c> registers.</summary>
public sealed class IsentWebhookOptions
{
    /// <summary>The endpoint's signing secret, <c>whsec_...</c> (<c>"Isent:Webhooks:Secret"</c>).</summary>
    public string? Secret { get; set; }

    /// <summary>How far a webhook's timestamp may be from now, either way; default 5 minutes.</summary>
    public TimeSpan Tolerance { get; set; } = WebhookVerifier.DefaultTolerance;
}
