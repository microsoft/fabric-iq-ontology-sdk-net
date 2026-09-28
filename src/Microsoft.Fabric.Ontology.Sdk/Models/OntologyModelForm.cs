// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// Selects the form returned by an ontology model read.
/// </summary>
public readonly struct OntologyModelForm : IEquatable<OntologyModelForm>
{
    private readonly string _value;

    /// <summary>
    /// Initializes a model form.
    /// </summary>
    /// <param name="value">The service-defined form value.</param>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    public OntologyModelForm(string value)
    {
        _value = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>
    /// Gets the projection-free stored form.
    /// </summary>
    public static OntologyModelForm Canonical { get; } = new("Canonical");

    /// <summary>
    /// Gets the form with projected concepts materialized.
    /// </summary>
    public static OntologyModelForm Expanded { get; } = new("Expanded");

    /// <inheritdoc/>
    public bool Equals(OntologyModelForm other) =>
        string.Equals(_value, other._value, StringComparison.Ordinal);

    /// <inheritdoc/>
    public override bool Equals(object? obj) =>
        obj is OntologyModelForm other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() =>
        _value is null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

    /// <inheritdoc/>
    public override string ToString() => _value ?? string.Empty;

    /// <summary>
    /// Compares two model forms.
    /// </summary>
    public static bool operator ==(OntologyModelForm left, OntologyModelForm right) => left.Equals(right);

    /// <summary>
    /// Compares two model forms.
    /// </summary>
    public static bool operator !=(OntologyModelForm left, OntologyModelForm right) => !left.Equals(right);
}
