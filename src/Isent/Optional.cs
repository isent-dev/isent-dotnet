using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using Isent.Internal;

namespace Isent;

/// <summary>
/// A field of an update request that tells "leave it" from "clear it". Unset (the default) leaves the field out of
/// the request; set, it is sent, and setting it to null sends <c>null</c>, which clears the value:
/// <code>
/// new UpdateContactRequest { FirstName = "Amira", LastName = null } // sends {"first_name":"Amira","last_name":null}
/// </code>
/// </summary>
/// <typeparam name="T">The field's type.</typeparam>
[JsonConverter(typeof(OptionalJsonConverterFactory))]
[SuppressMessage("Naming", "CA1716:Identifiers should not match keywords", Justification = "Optional is the established name for this wrapper; VB callers can qualify it.")]
public readonly struct Optional<T> : IEquatable<Optional<T>>, IOptionalValue
{
    private readonly T _value;

    /// <summary>A set value (null included).</summary>
    /// <param name="value">The value to send.</param>
    public Optional(T value)
    {
        _value = value;
        IsSet = true;
    }

    /// <summary>Whether the field is sent.</summary>
    public bool IsSet { get; }

    /// <summary>The value; the type's default when unset.</summary>
    public T Value => _value;

    /// <summary>A set value (null included).</summary>
    /// <param name="value">The value to send.</param>
    public static implicit operator Optional<T>(T value) => new(value);

    /// <summary>Whether two optionals are both unset, or both set to equal values.</summary>
    /// <param name="left">One optional.</param>
    /// <param name="right">The other.</param>
    public static bool operator ==(Optional<T> left, Optional<T> right) => left.Equals(right);

    /// <summary>The opposite of <c>==</c>.</summary>
    /// <param name="left">One optional.</param>
    /// <param name="right">The other.</param>
    public static bool operator !=(Optional<T> left, Optional<T> right) => !left.Equals(right);

    /// <inheritdoc />
    public bool Equals(Optional<T> other) =>
        IsSet == other.IsSet && (!IsSet || EqualityComparer<T>.Default.Equals(_value, other._value));

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is Optional<T> other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => IsSet ? (_value is null ? 1 : _value.GetHashCode()) : 0;

    /// <inheritdoc />
    public override string ToString() => IsSet ? (_value?.ToString() ?? "null") : "(unset)";
}
