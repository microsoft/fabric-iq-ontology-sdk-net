// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Microsoft.Fabric.Ontology.Sdk.Tmsl;

/// <summary>
/// Default <see cref="IOntologyDefinitionCodec"/> that reads and writes the canonical TMSL++
/// <c>model.bim</c> payload using <see cref="System.Text.Json"/>.
/// </summary>
internal sealed class TmslPlusPlusCodec : IOntologyDefinitionCodec
{
    private static readonly JsonSerializerOptions ReadOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>A shared default instance.</summary>
    public static TmslPlusPlusCodec Instance { get; } = new();

    /// <inheritdoc/>
    public TmslDocument Decode(string modelBimJson)
    {
        if (string.IsNullOrWhiteSpace(modelBimJson))
        {
            throw new ArgumentException("The model.bim payload must not be null or empty.", nameof(modelBimJson));
        }

        var document = JsonSerializer.Deserialize<TmslDocument>(modelBimJson, ReadOptions)
            ?? throw new JsonException("The model.bim payload deserialized to null.");

        return document;
    }

    /// <inheritdoc/>
    public string Encode(TmslDocument document)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        return JsonSerializer.Serialize(document, WriteOptions);
    }
}
