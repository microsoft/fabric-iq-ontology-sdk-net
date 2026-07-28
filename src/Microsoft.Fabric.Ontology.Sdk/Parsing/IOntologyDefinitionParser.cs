// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Collections.Generic;
using Microsoft.AnalysisServices.Tabular;

namespace Microsoft.Fabric.Ontology.Sdk.Parsing;

/// <summary>
/// Parses ontology definition documents — in both TMSL++ and TMDL++ form — into the
/// Tabular Object Model (TOM) <see cref="Database"/> graph, and serializes them back.
/// </summary>
/// <remarks>
/// <para>
/// This is the internal seam that isolates the TMDL++/TMSL++ (de)serialization engine from the
/// rest of the SDK. It deliberately traffics in TOM types (<see cref="Database"/>,
/// <see cref="Model"/>, <see cref="Entity"/>, …) but is <see langword="internal"/>: TOM is an
/// implementation detail and must never appear on the SDK's public surface, nor flow to
/// consumers as a usable binding.
/// </para>
/// <para>
/// The concrete implementation is backed by the ontology-aware Analysis Services ObjectModels
/// package, which recognizes the ontology extensions (<c>entities</c>,
/// <c>entityRelationships</c>) as first-class TOM objects.
/// </para>
/// </remarks>
internal interface IOntologyDefinitionParser
{
    /// <summary>
    /// Parses a single ontology TMSL++ (<c>model.bim</c>) JSON document.
    /// </summary>
    /// <param name="modelBimJson">The raw <c>model.bim</c> JSON payload.</param>
    /// <returns>The parsed TOM database.</returns>
    Database ParseTmsl(string modelBimJson);

    /// <summary>
    /// Parses an ontology TMDL++ definition supplied as its constituent parts.
    /// </summary>
    /// <param name="parts">
    /// The TMDL parts keyed by their relative path (for example <c>model.tmdl</c>,
    /// <c>tables/Holidays.tmdl</c>, <c>entities/Holiday.tmdl</c>), each mapped to its text content.
    /// </param>
    /// <returns>The parsed TOM database.</returns>
    Database ParseTmdl(IReadOnlyDictionary<string, string> parts);

    /// <summary>
    /// Serializes a TOM database to its TMDL++ parts, keyed by relative path.
    /// </summary>
    /// <param name="database">The TOM database to serialize.</param>
    /// <returns>The TMDL parts keyed by relative path.</returns>
    IReadOnlyDictionary<string, string> SerializeTmdl(Database database);
}
