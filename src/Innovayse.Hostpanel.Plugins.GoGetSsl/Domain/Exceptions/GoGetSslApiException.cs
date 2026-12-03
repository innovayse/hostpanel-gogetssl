using System.Net;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Exceptions;

/// <summary>
/// An answer or a state of GoGetSSL that leaves the outcome of an operation unknown: a rate limit, a server error, an
/// answer that is not the documented JSON, an answer that is too large or too slow, a platform that cannot be reached, or
/// an order whose placement cannot be settled. The host treats the operation as unfinished and retries it. The message
/// names the operation, the HTTP status and a short problem, and nothing else: no response body, no address, no auth key,
/// no CSR and no credential. It never carries an inner exception, because the message of a transport fault holds the
/// address, and the address of a GoGetSSL call holds the auth key.
/// </summary>
public sealed class GoGetSslApiException : Exception
{
    /// <summary>Initializes the exception for a problem that has no single call.</summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="problem">What was wrong, in words that carry no vendor text and no caller value.</param>
    public GoGetSslApiException(GoGetSslApiFailureKind kind, string problem)
        : base($"GoGetSSL: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>Initializes the exception for a problem with one call that has no HTTP status.</summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call, for example <c>get order status</c>.</param>
    /// <param name="problem">What was wrong, in words that carry no vendor text and no caller value.</param>
    public GoGetSslApiException(GoGetSslApiFailureKind kind, string operation, string problem)
        : base($"GoGetSSL {operation}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>Initializes the exception for an answer of GoGetSSL.</summary>
    /// <param name="kind">Why the outcome is unknown.</param>
    /// <param name="operation">The label of the call.</param>
    /// <param name="httpStatus">The HTTP status GoGetSSL answered.</param>
    /// <param name="problem">What was wrong, in words that carry no vendor text and no caller value.</param>
    public GoGetSslApiException(GoGetSslApiFailureKind kind, string operation, HttpStatusCode httpStatus, string problem)
        : base($"GoGetSSL {operation} failed with HTTP {(int)httpStatus}: {problem}.")
    {
        Kind = kind;
    }

    /// <summary>Gets why the outcome is unknown.</summary>
    public GoGetSslApiFailureKind Kind { get; }
}
