// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Defines the allowed value types for entity type properties.
/// This is an extensible enum following the Azure SDK pattern.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="PropertyValueType"/> struct.
/// </remarks>
/// <param name="value">The string value of the property value type.</param>
/// <exception cref="ArgumentNullException"><paramref name="value"/> is <c>null</c>.</exception>
public readonly struct PropertyValueType(string value) : IEquatable<PropertyValueType>
{
    private readonly string _value = value ?? throw new ArgumentNullException(nameof(value));

    /// <summary> String value type. </summary>
    public static PropertyValueType String { get; } = new("String");

    /// <summary> Boolean value type. </summary>
    public static PropertyValueType Boolean { get; } = new("Boolean");

    /// <summary> DateTime value type. </summary>
    public static PropertyValueType DateTime { get; } = new("DateTime");

    /// <summary> Object value type. </summary>
    public static PropertyValueType Object { get; } = new("Object");

    /// <summary> BigInt (64-bit integer) value type. </summary>
    public static PropertyValueType BigInt { get; } = new("BigInt");

    /// <summary> Double (floating point) value type. </summary>
    public static PropertyValueType Double { get; } = new("Double");

    /// <inheritdoc/>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override bool Equals(object? obj)
    {
        return obj is PropertyValueType other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(PropertyValueType other)
    {
        return string.Equals(_value, other._value, StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override int GetHashCode()
    {
        return _value?.GetHashCode() ?? 0;
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return _value ?? string.Empty;
    }

    /// <summary> Determines if two <see cref="PropertyValueType"/> values are the same. </summary>
    public static bool operator ==(PropertyValueType left, PropertyValueType right)
    {
        return left.Equals(right);
    }

    /// <summary> Determines if two <see cref="PropertyValueType"/> values are not the same. </summary>
    public static bool operator !=(PropertyValueType left, PropertyValueType right)
    {
        return !left.Equals(right);
    }

    /// <summary> Converts a string to a <see cref="PropertyValueType"/>. </summary>
    public static implicit operator PropertyValueType(string value)
    {
        return new(value);
    }
}
