// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>A resource attached to an ontology entity. Link discriminators are case-sensitive wire values.</summary>
public abstract class OntologyResourceLink : JsonNodeBackedModel
{
    private protected OntologyResourceLink(string type) => SetString(JsonPropertyNames.Type, type);

    private protected OntologyResourceLink(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the open discriminator, including values introduced by newer service versions.</summary>
    public string? Type => GetString(JsonPropertyNames.Type);

    /// <summary>Gets or sets a description of the link, not the referenced item.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets the link's annotations.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>Gets the link's alternative terms.</summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    internal static OntologyResourceLink Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type) == "FabricItem"
            ? new OntologyFabricItemResourceLink(node)
            : new OntologyUnknownResourceLink(node);
}

/// <summary>
/// A Fabric item link with a nested direct or variable reference. The item's Fabric type is
/// not persisted; any Fabric item type can be referenced.
/// </summary>
public sealed class OntologyFabricItemResourceLink : OntologyResourceLink
{
    /// <summary>Initializes a link with the exact wire discriminator <c>FabricItem</c>.</summary>
    public OntologyFabricItemResourceLink() : base("FabricItem")
    {
    }

    internal OntologyFabricItemResourceLink(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the required nested item reference.</summary>
    public OntologyFabricItemReference? Item
    {
        get => GetObject(JsonPropertyNames.Item, OntologyFabricItemReference.Create);
        set => SetObject(JsonPropertyNames.Item, value);
    }
}

/// <summary>A future resource-link variant. It remains visible and retains its complete JSON.</summary>
public sealed class OntologyUnknownResourceLink : OntologyResourceLink
{
    internal OntologyUnknownResourceLink(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// A Fabric item reference nested inside a FabricItem resource link. The known wire variants
/// are <c>ById</c> and <c>ByVariable</c>; no Fabric service client is required to author either.
/// </summary>
public abstract class OntologyFabricItemReference : JsonNodeBackedModel
{
    private protected OntologyFabricItemReference(string referenceType) =>
        SetString(JsonPropertyNames.ReferenceType, referenceType);

    private protected OntologyFabricItemReference(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets the exact, open wire discriminator.</summary>
    public string? ReferenceType => GetString(JsonPropertyNames.ReferenceType);

    internal static OntologyFabricItemReference Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.ReferenceType) switch
        {
            "ById" => new OntologyFabricItemDirectReference(node),
            "ByVariable" => new OntologyFabricItemVariableReference(node),
            _ => new OntologyUnknownFabricItemReference(node)
        };
}

/// <summary>A Fabric item identified directly by workspace and item GUIDs.</summary>
public sealed class OntologyFabricItemDirectReference : OntologyFabricItemReference
{
    /// <summary>Initializes a direct reference for in-memory authoring. Fabric validates the identifiers on update.</summary>
    public OntologyFabricItemDirectReference() : base("ById")
    {
    }

    /// <summary>Initializes a direct reference with both identifiers.</summary>
    /// <param name="workspaceId">The workspace that owns the item.</param>
    /// <param name="itemId">The referenced Fabric item.</param>
    public OntologyFabricItemDirectReference(Guid workspaceId, Guid itemId) : this()
    {
        WorkspaceId = workspaceId;
        ItemId = itemId;
    }

    internal OntologyFabricItemDirectReference(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the workspace identifier. A typed edit writes canonical GUID D format.</summary>
    public Guid? WorkspaceId
    {
        get => GetGuid(JsonPropertyNames.WorkspaceId);
        set => SetGuid(JsonPropertyNames.WorkspaceId, value);
    }

    /// <summary>Gets or sets the Fabric item identifier. A typed edit writes canonical GUID D format.</summary>
    public Guid? ItemId
    {
        get => GetGuid(JsonPropertyNames.ItemId);
        set => SetGuid(JsonPropertyNames.ItemId, value);
    }
}

/// <summary>A Fabric Variable Library reference whose value is an ItemReference.</summary>
public sealed class OntologyFabricItemVariableReference : OntologyFabricItemReference
{
    /// <summary>Initializes a variable-backed reference.</summary>
    public OntologyFabricItemVariableReference() : base("ByVariable")
    {
    }

    internal OntologyFabricItemVariableReference(JsonObject node) : base(node)
    {
    }

    /// <summary>
    /// Gets or sets the full variable token, such as <c>$(/**/Library/Dashboard)</c>.
    /// The SDK preserves its spelling and does not resolve the variable or inspect the referenced item.
    /// </summary>
    public string? VariableReference
    {
        get => GetString(JsonPropertyNames.VariableReference);
        set => SetString(JsonPropertyNames.VariableReference, value);
    }
}

/// <summary>An unrecognized nested Fabric item reference, preserved without conversion.</summary>
public sealed class OntologyUnknownFabricItemReference : OntologyFabricItemReference
{
    internal OntologyUnknownFabricItemReference(JsonObject node) : base(node)
    {
    }
}
