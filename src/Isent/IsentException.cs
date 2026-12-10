using System;
using System.Collections.Generic;

namespace Isent;

/// <summary>
/// Every failure the client reports, from the API or from the client itself. Branch on <see cref="Name"/> (see
/// <see cref="IsentErrorNames"/>), not on the message.
/// </summary>
public class IsentException : Exception
{
    private static readonly IReadOnlyDictionary<string, string> NoHeaders =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates an error named <c>unknown_error</c>.</summary>
    public IsentException()
        : this(IsentErrorNames.UnknownError, "The isent client failed.")
    {
    }

    /// <summary>Creates an error named <c>unknown_error</c>.</summary>
    /// <param name="message">What went wrong.</param>
    public IsentException(string message)
        : this(IsentErrorNames.UnknownError, message)
    {
    }

    /// <summary>Creates an error named <c>unknown_error</c>.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public IsentException(string message, Exception innerException)
        : this(IsentErrorNames.UnknownError, message, innerException: innerException)
    {
    }

    /// <summary>Creates an error.</summary>
    /// <param name="name">The error name, such as <c>validation_error</c>.</param>
    /// <param name="message">What went wrong, for people.</param>
    /// <param name="statusCode">The HTTP status; null when no response arrived.</param>
    /// <param name="requestId">The platform request id from the response headers.</param>
    /// <param name="headers">The response headers.</param>
    /// <param name="innerException">The cause.</param>
    public IsentException(
        string name,
        string message,
        int? statusCode = null,
        string? requestId = null,
        IReadOnlyDictionary<string, string>? headers = null,
        Exception? innerException = null)
        : base(message, innerException)
    {
        Name = name ?? IsentErrorNames.UnknownError;
        StatusCode = statusCode;
        RequestId = requestId;
        Headers = headers ?? NoHeaders;
    }

    /// <summary>
    /// The error name: one of the API's (<c>validation_error</c>, <c>not_found</c>, <c>rate_limit_exceeded</c> ...) or
    /// the client's (<c>missing_api_key</c>, <c>network_error</c>, <c>timeout</c>, <c>invalid_attachment</c>,
    /// <c>unknown_error</c>). Names the API adds later are kept as they are.
    /// </summary>
    public string Name { get; }

    /// <summary>The HTTP status of the response; null when no response arrived (network error, timeout).</summary>
    public int? StatusCode { get; }

    /// <summary>The platform request id (<c>x-request-id</c>, else <c>x-vercel-id</c>), for support.</summary>
    public string? RequestId { get; }

    /// <summary>The response headers with lowercase names; empty when no response arrived.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <inheritdoc />
    public override string ToString() =>
        $"{GetType().FullName}: {Name}{(StatusCode is { } status ? $" ({status})" : "")}: {Message}"
        + (RequestId is null ? "" : $" [request {RequestId}]")
        + (InnerException is null ? "" : $"{Environment.NewLine} ---> {InnerException}");
}
