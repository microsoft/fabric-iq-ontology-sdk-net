// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.ComponentModel;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Defines the allowed data binding types for entity type data bindings.
/// This is an extensible enum following the Azure SDK pattern.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="DataBindingType"/> struct.
/// </remarks>
/// <param name="value">The string value of the data binding type.</param>
/// <exception cref="ArgumentNullException"><paramref name="value"/> is <c>null</c>.</exception>
public readonly struct DataBindingType(string value) : IEquatable<DataBindingType>
{
    private readonly string _value = value ?? throw new ArgumentNullException(nameof(value));

    /// <summary> Non-time-series (static) data binding. </summary>
    public static DataBindingType NonTimeSeries { get; } = new("NonTimeSeries");

    /// <summary> Time-series data binding. </summary>
    public static DataBindingType TimeSeries { get; } = new("TimeSeries");

    /// <inheritdoc/>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public override bool Equals(object? obj)
    {
        return obj is DataBindingType other && Equals(other);
    }

    /// <inheritdoc/>
    public bool Equals(DataBindingType other)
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

    /// <summary> Determines if two <see cref="DataBindingType"/> values are the same. </summary>
    public static bool operator ==(DataBindingType left, DataBindingType right)
    {
        return left.Equals(right);
    }

    /// <summary> Determines if two <see cref="DataBindingType"/> values are not the same. </summary>
    public static bool operator !=(DataBindingType left, DataBindingType right)
    {
        return !left.Equals(right);
    }

    /// <summary> Converts a string to a <see cref="DataBindingType"/>. </summary>
    public static implicit operator DataBindingType(string value)
    {
        return new(value);
    }
}
