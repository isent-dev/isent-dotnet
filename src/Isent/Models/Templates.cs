using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Isent;

/// <summary>A variable of a template.</summary>
public sealed record TemplateVariable
{
    /// <summary>The variable's key, as used in <c>{{key}}</c>.</summary>
    [JsonPropertyName("key")]
    public required string Key { get; init; }

    /// <summary>Its type: <c>string</c>, <c>number</c>, <c>url</c> or <c>date</c>.</summary>
    [JsonPropertyName("type")]
    public required string Type { get; init; }

    /// <summary>The value used when a send leaves the variable out.</summary>
    [JsonPropertyName("fallback")]
    public string? Fallback { get; init; }

    /// <summary>
    /// true: a send fails unless it passes this variable (the fallback is not used). false: optional, empty when
    /// neither a value nor a fallback is given. Null (left out): the fallback, else the send fails.
    /// </summary>
    [JsonPropertyName("required")]
    public bool? Required { get; init; }
}

/// <summary>An email template.</summary>
public sealed record Template : IsentModel
{
    /// <summary>Always <c>template</c>.</summary>
    [JsonPropertyName("object")]
    public string Object { get; init; } = "template";

    /// <summary>Unique id, starts with <c>tmpl_</c>.</summary>
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    /// <summary>The template's name.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    /// <summary>The alias, usable instead of the id.</summary>
    [JsonPropertyName("alias")]
    public string? Alias { get; init; }

    /// <summary>The subject.</summary>
    [JsonPropertyName("subject")]
    public string Subject { get; init; } = "";

    /// <summary>The preheader inbox lists show after the subject. Sends add it to the top of the html, hidden.</summary>
    [JsonPropertyName("preview_text")]
    public string? PreviewText { get; init; }

    /// <summary>
    /// How the template is edited: <c>visual</c>, built in the dashboard's visual editor, which renders html and text;
    /// <c>html</c>, html written by hand. Setting html through the API makes a template html.
    /// </summary>
    [JsonPropertyName("editor")]
    public string Editor { get; init; } = "";

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The reply-to address.</summary>
    [JsonPropertyName("reply_to")]
    public string? ReplyTo { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string Html { get; init; } = "";

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>The variables.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyList<TemplateVariable> Variables { get; init; } = Array.Empty<TemplateVariable>();

    /// <summary><c>draft</c> or <c>published</c>.</summary>
    [JsonPropertyName("status")]
    public string Status { get; init; } = "";

    /// <summary>The version sends use; null until published.</summary>
    [JsonPropertyName("published_version")]
    public int? PublishedVersion { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset CreatedAt { get; init; }

    /// <summary>When it last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset UpdatedAt { get; init; }
}

/// <summary>The parameters of <c>templates.create</c>: a draft.</summary>
public sealed record CreateTemplateRequest
{
    /// <summary>The name, 1 to 120 characters.</summary>
    [JsonPropertyName("name")]
    public required string Name { get; init; }

    /// <summary>An alias: lowercase letters, digits and dashes.</summary>
    [JsonPropertyName("alias")]
    public string? Alias { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>
    /// The preheader inbox lists show after the subject, up to 500 characters; sends add it to the top of the html,
    /// hidden.
    /// </summary>
    [JsonPropertyName("preview_text")]
    public string? PreviewText { get; init; }

    /// <summary>The sender.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The reply-to address.</summary>
    [JsonPropertyName("reply_to")]
    public string? ReplyTo { get; init; }

    /// <summary>The HTML body.</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>The variables.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyList<TemplateVariable>? Variables { get; init; }
}

/// <summary>
/// The parameters of <c>templates.update</c> (changes the draft). Properties left unset are not changed; an empty
/// <see cref="Variables"/> list is sent as one and removes every variable.
/// </summary>
public sealed record UpdateTemplateRequest
{
    /// <summary>The name, 1 to 120 characters.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The alias; set to null to remove it.</summary>
    [JsonPropertyName("alias")]
    public Optional<string?> Alias { get; init; }

    /// <summary>The subject, up to 998 characters.</summary>
    [JsonPropertyName("subject")]
    public string? Subject { get; init; }

    /// <summary>
    /// The preheader inbox lists show after the subject, up to 500 characters; sends add it to the top of the html,
    /// hidden. Set to null to clear it.
    /// </summary>
    [JsonPropertyName("preview_text")]
    public Optional<string?> PreviewText { get; init; }

    /// <summary>The sender; set to null to clear it.</summary>
    [JsonPropertyName("from")]
    public Optional<string?> From { get; init; }

    /// <summary>The reply-to address; set to null to clear it.</summary>
    [JsonPropertyName("reply_to")]
    public Optional<string?> ReplyTo { get; init; }

    /// <summary>The HTML body. Setting it makes the template an html template (editor <c>html</c>).</summary>
    [JsonPropertyName("html")]
    public string? Html { get; init; }

    /// <summary>The plain-text body; set to null to clear it.</summary>
    [JsonPropertyName("text")]
    public Optional<string?> Text { get; init; }

    /// <summary>The variables, replacing the current ones.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyList<TemplateVariable>? Variables { get; init; }
}
