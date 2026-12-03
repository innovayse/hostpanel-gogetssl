using System.Diagnostics.CodeAnalysis;
using Innovayse.Hostpanel.Plugins.GoGetSsl.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.GoGetSsl.Domain;

/// <summary>The answer of one call to GoGetSSL: a value, or a clear refusal. An unknown outcome is never a result: it is thrown.</summary>
/// <typeparam name="T">The kind of value a success carries.</typeparam>
public sealed class GoGetSslResult<T>
    where T : class
{
    /// <summary>Initializes the result; private so the value and the failure can never both be set.</summary>
    /// <param name="value">The value of a success, or <see langword="null"/>.</param>
    /// <param name="failure">The refusal, or <see langword="null"/>.</param>
    private GoGetSslResult(T? value, GoGetSslFailure? failure)
    {
        Value = value;
        Failure = failure;
    }

    /// <summary>Gets the value of a success, or <see langword="null"/> for a refusal.</summary>
    public T? Value { get; }

    /// <summary>Gets the refusal, or <see langword="null"/> for a success.</summary>
    public GoGetSslFailure? Failure { get; }

    /// <summary>Gets the refusal of a result that is not a success; <see cref="GoGetSslFailure.Other"/> for a success, which a caller never asks.</summary>
    public GoGetSslFailure Refusal => Failure ?? GoGetSslFailure.Other;

    /// <summary>Tells whether the result is a success and hands out its value.</summary>
    /// <param name="value">The value of a success, otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> for a success.</returns>
    public bool IsAccepted([NotNullWhen(true)] out T? value)
    {
        value = Value;
        return Failure is null && value is not null;
    }

    /// <summary>Builds a success.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The result.</returns>
    public static GoGetSslResult<T> Accept(T value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new GoGetSslResult<T>(value, null);
    }

    /// <summary>Builds a refusal.</summary>
    /// <param name="failure">The refusal.</param>
    /// <returns>The result.</returns>
    public static GoGetSslResult<T> Fail(GoGetSslFailure failure)
    {
        return new GoGetSslResult<T>(null, failure);
    }
}
