// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.AnalysisServices.Tabular;
using Microsoft.AnalysisServices.Tabular.Extensions;
using Microsoft.AnalysisServices.Tabular.Serialization;

namespace Microsoft.Fabric.Ontology.Sdk.Parsing;

/// <summary>
/// <see cref="IOntologyDefinitionParser"/> backed by the ontology-aware Analysis Services
/// Tabular Object Model (TOM) engine bundled with the SDK.
/// </summary>
/// <remarks>
/// <para>
/// TMSL++ is parsed with <c>JsonSerializer.DeserializeDatabase</c> after the
/// payload is reshaped by <see cref="OntologyDefinitionNormalizer"/>. TMDL++ is parsed with
/// <see cref="TmdlSerializer"/>, which is folder-based, so the supplied parts are materialized
/// to a temporary directory for the duration of the call.
/// </para>
/// <para>
/// Both directions request the maximum compatibility level so the newest object-model schema —
/// the one that includes the ontology <c>entities</c>/<c>entityRelationships</c> — is applied.
/// </para>
/// </remarks>
internal sealed class TomOntologyDefinitionParser : IOntologyDefinitionParser
{
    /// <summary>A shared default instance.</summary>
    public static TomOntologyDefinitionParser Instance { get; } = new();

    // TOM's TMDL deserializer, like its TMSL deserializer, gates the ontology objects behind the
    // compatibility level. Requesting int.MaxValue selects the newest schema that includes them.
    private static readonly MetadataDeserializationOptions TmdlDeserializationOptions =
        MetadataDeserializationOptions.Default.WithCompatibilityOptions(
            MetadataCompatibilityOptions.Default.WithTargetCompatibilityLevel(int.MaxValue));

    /// <inheritdoc/>
    public Database ParseTmsl(string modelBimJson)
    {
        string normalized = OntologyDefinitionNormalizer.Normalize(modelBimJson);
        return JsonSerializer.DeserializeDatabase(normalized);
    }

    /// <inheritdoc/>
    public Database ParseTmdl(IReadOnlyDictionary<string, string> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);

        if (parts.Count == 0)
        {
            throw new ArgumentException("At least one TMDL part is required.", nameof(parts));
        }

        string folder = CreateTempFolder();
        try
        {
            MaterializeParts(parts, folder);
            return TmdlSerializer.DeserializeDatabaseFromFolder(folder, TmdlDeserializationOptions);
        }
        finally
        {
            TryDeleteFolder(folder);
        }
    }

    /// <inheritdoc/>
    public IReadOnlyDictionary<string, string> SerializeTmdl(Database database)
    {
        ArgumentNullException.ThrowIfNull(database);

        string folder = CreateTempFolder();
        try
        {
            TmdlSerializer.SerializeDatabaseToFolder(database, folder);
            return ReadParts(folder);
        }
        finally
        {
            TryDeleteFolder(folder);
        }
    }

    private static string CreateTempFolder()
    {
        string folder = Path.Combine(Path.GetTempPath(), "ontology-tmdl-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static void MaterializeParts(IReadOnlyDictionary<string, string> parts, string folder)
    {
        foreach (var part in parts)
        {
            string relativePath = part.Key.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(folder, relativePath));

            // Guard against path traversal in the supplied part keys.
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            if (!fullPath.StartsWith(root, StringComparison.Ordinal))
            {
                throw new ArgumentException($"TMDL part path '{part.Key}' escapes the definition root.", nameof(parts));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            File.WriteAllText(fullPath, part.Value);
        }
    }

    private static Dictionary<string, string> ReadParts(string folder)
    {
        var parts = new Dictionary<string, string>(StringComparer.Ordinal);
        string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;

        foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
        {
            string relativePath = Path.GetFullPath(file).Substring(root.Length).Replace(Path.DirectorySeparatorChar, '/');
            parts[relativePath] = File.ReadAllText(file);
        }

        return parts;
    }

    private static void TryDeleteFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, recursive: true);
            }
        }
        catch (IOException)
        {
            // Best-effort cleanup of a temp folder; a leftover directory must not fail a parse.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of a temp folder; a leftover directory must not fail a parse.
        }
    }
}
