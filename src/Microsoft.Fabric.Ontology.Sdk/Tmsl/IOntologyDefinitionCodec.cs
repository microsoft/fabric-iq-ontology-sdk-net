// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

namespace Microsoft.Fabric.Ontology.Sdk.Tmsl;

/// <summary>
/// Serializes and deserializes the canonical TMSL++ (ontology v2) definition document — the
/// single <c>model.bim</c> part read from / written to the Fabric item-definition API with
/// <c>?format=TMSL</c>.
/// </summary>
/// <remarks>
/// This is the seam that isolates the on-disk/on-the-wire format from the rest of the SDK.
/// Keeping (de)serialization behind an interface means a future TOM-backed core (Option C)
/// can replace the hand-rolled System.Text.Json implementation without touching callers.
/// </remarks>
internal interface IOntologyDefinitionCodec
{
    /// <summary>Deserializes the <c>model.bim</c> JSON text into a <see cref="TmslDocument"/>.</summary>
    /// <param name="modelBimJson">The raw JSON payload of the <c>model.bim</c> part.</param>
    /// <returns>The parsed TMSL++ document.</returns>
    TmslDocument Decode(string modelBimJson);

    /// <summary>Serializes a <see cref="TmslDocument"/> to the canonical <c>model.bim</c> JSON text.</summary>
    /// <param name="document">The TMSL++ document to write.</param>
    /// <returns>The JSON payload for the <c>model.bim</c> part.</returns>
    string Encode(TmslDocument document);
}
