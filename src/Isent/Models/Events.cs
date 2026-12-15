using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>The parameters of <c>events.send</c>.</summary>
public sealed record SendEventRequest
{
    /// <summary>The event name, such as <c>user.signed_up</c> (2 to 64 characters).</summary>
    [JsonPropertyName("event")]
    public required string Event { get; init; }

    /// <summary>The contact the event is about.</summary>
    [JsonPropertyName("contact_id")]
    public string? ContactId { get; init; }

    /// <summary>Or the contact's email; an unknown address becomes a new contact.</summary>
    [JsonPropertyName("email")]
    public string? Email { get; init; }

    /// <summary>Data for the automation's blocks, up to 16 KB; keys are sent as written.</summary>
    [JsonPropertyName("payload")]
    public IReadOnlyDictionary<string, object?>? Payload { get; init; }
}

/// <summary>The answer to <c>events.send</c>.</summary>
public sealed record EventAccepted : IsentModel
{
    /// <summary>Always <c>event</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "event";

    /// <summary>The event name.</summary>
    [JsonPropertyName("event")]
    public string Event { get; init; } = "";

    /// <summary>The contact the event is about (created when the email was new).</summary>
    [JsonPropertyName("contact_id")]
    public string ContactId { get; init; } = "";

    /// <summary>The automation runs this event started.</summary>
    [JsonPropertyName("runs")]
    public IReadOnlyList<AutomationRun> Runs { get; init; } = Array.Empty<AutomationRun>();

    /// <summary>True when the monthly allowance blocked additional matching runs.</summary>
    [JsonPropertyName("limit_reached")]
    public bool? LimitReached { get; init; }
}

/// <summary>A run of an automation.</summary>
public sealed record AutomationRun
{
    /// <summary>Always <c>automation_run</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "automation_run";

    /// <summary>Unique id, starts with <c>run_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The automation's id.</summary>
    [JsonPropertyName("automation_id")]
    public string AutomationId { get; init; } = "";

    /// <summary><c>running</c>, <c>waiting</c>, <c>completed</c>, <c>failed</c>, <c>canceled</c> or <c>exited</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";
}
