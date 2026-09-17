// Copyright (c) Microsoft Corporation. All rights reserved.
// Licensed under the MIT License.

using System.Text.Json.Nodes;

namespace Microsoft.Fabric.Ontology.Sdk.Models;

/// <summary>
/// A namespace declaration in <c>model.namespaces</c>. Fabric validates namespace references
/// and supplies the reserved default namespace when required.
/// </summary>
public class OntologyNamespace : JsonNodeBackedModel
{
    /// <summary>Initializes an empty namespace declaration.</summary>
    public OntologyNamespace()
    {
    }

    internal OntologyNamespace(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the namespace name. This is not a composite concept name.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the stable lineage tag. The reserved default namespace uses <c>default</c>.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the description. A pre-existing line-array representation is retained on edit.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets the mutable annotation collection, backed by the original JSON array.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>Creates the reserved default namespace declaration.</summary>
    /// <returns>A new namespace whose name and lineage tag are both <c>default</c>.</returns>
    public static OntologyNamespace CreateDefault() =>
        new() { Name = OntologyQualifiedName.DefaultNamespace, LineageTag = "default" };
}

/// <summary>
/// Shared property metadata in <c>model.reusableProperties</c>. Reusable properties are global,
/// unbound declarations. Each referencing entity property owns its own data type and binding.
/// </summary>
/// <remarks>
/// The current local REST contract carries only name, description and lineage tag. Annotation and
/// synonym APIs support the newer engine metamodel; that REST checkout drops those fields.
/// </remarks>
public class OntologyReusableProperty : JsonNodeBackedModel
{
    /// <summary>Initializes an empty reusable property.</summary>
    public OntologyReusableProperty()
    {
    }

    internal OntologyReusableProperty(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the global reusable-property name, without a namespace prefix.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetString(JsonPropertyNames.Name, value);
    }

    /// <summary>Gets or sets the stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the shared description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets the shared annotations. Fabric composes inherited metadata; the SDK does not copy it.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>Gets the alternative terms in authored order.</summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);
}

/// <summary>
/// A natural-language business rule and its typed concept references. The SDK stores the
/// statement; it neither evaluates it nor resolves references.
/// </summary>
public class OntologyRule : JsonNodeBackedModel
{
    /// <summary>Initializes an empty rule.</summary>
    public OntologyRule()
    {
    }

    internal OntologyRule(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the composite rule name. Setting it removes stale derived name fields.</summary>
    public virtual string? Name
    {
        get => GetString(JsonPropertyNames.Name);
        set => SetWireName(value);
    }

    /// <summary>Gets or sets the qualified rule name, writing only the composite wire name.</summary>
    public virtual OntologyQualifiedName? QualifiedName
    {
        get => GetQualifiedName();
        set => SetQualifiedName(value);
    }

    /// <summary>Gets the namespace derived from the rule's qualified name.</summary>
    public virtual string? Namespace => GetQualifiedName()?.Namespace;

    /// <summary>Gets the display name derived from the rule's qualified name.</summary>
    public virtual string? DisplayName => GetQualifiedName()?.DisplayName;

    /// <summary>Gets or sets the stable lineage tag.</summary>
    public virtual string? LineageTag
    {
        get => GetString(JsonPropertyNames.LineageTag);
        set => SetString(JsonPropertyNames.LineageTag, value);
    }

    /// <summary>Gets or sets the required natural-language statement.</summary>
    public virtual string? Statement
    {
        get => GetText(JsonPropertyNames.Statement);
        set => SetText(JsonPropertyNames.Statement, value);
    }

    /// <summary>Gets or sets the rule description.</summary>
    public virtual string? Description
    {
        get => GetText(JsonPropertyNames.Description);
        set => SetText(JsonPropertyNames.Description, value);
    }

    /// <summary>Gets the annotations attached to this rule.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    /// <summary>Gets the rule's alternative terms.</summary>
    public virtual IList<string> Synonyms => CreateStringList(JsonPropertyNames.Synonyms);

    /// <summary>Gets the referenced entities and their property scopes.</summary>
    public virtual IList<OntologyRuleEntityReference> ReferencedEntities =>
        CreateObjectList(JsonPropertyNames.ReferencedEntities, node => new OntologyRuleEntityReference(node));

    /// <summary>Gets referenced entity-relationship composite names, serialized as strings.</summary>
    public virtual IList<string> ReferencedRelationships => CreateStringList(JsonPropertyNames.ReferencedRelationships);

    /// <summary>Gets a qualified-name editing view over <see cref="ReferencedRelationships"/>.</summary>
    /// <remarks>Malformed string references appear as default values; the raw reference list remains unchanged.</remarks>
    public virtual IList<OntologyQualifiedName> ReferencedRelationshipQualifiedNames =>
        CreateQualifiedNameList(JsonPropertyNames.ReferencedRelationships);
}

/// <summary>An entity governed by a rule, optionally restricted to selected properties.</summary>
public class OntologyRuleEntityReference : JsonNodeBackedModel
{
    /// <summary>Initializes an empty rule reference.</summary>
    public OntologyRuleEntityReference()
    {
    }

    internal OntologyRuleEntityReference(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the referenced entity's composite name.</summary>
    public virtual string? Entity
    {
        get => GetString(JsonPropertyNames.Entity);
        set => SetString(JsonPropertyNames.Entity, value);
    }

    /// <summary>Gets or sets the referenced entity's qualified name.</summary>
    public virtual OntologyQualifiedName? EntityQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.Entity);
        set => SetQualifiedName(JsonPropertyNames.Entity, value);
    }

    /// <summary>
    /// Gets or sets the service-defined scope. Known values are <c>none</c>, <c>specific</c> and
    /// <c>all</c>. Only <c>specific</c> uses the properties array.
    /// </summary>
    public virtual string? PropertyScope
    {
        get => GetString(JsonPropertyNames.PropertyScope);
        set => SetString(JsonPropertyNames.PropertyScope, value);
    }

    /// <summary>Gets the selected property names. Reading an absent array does not create it.</summary>
    public virtual IList<string> Properties => CreateStringList(JsonPropertyNames.Properties);

    /// <summary>Gets a qualified-name editing view over <see cref="Properties"/>.</summary>
    /// <remarks>Malformed string references appear as default values; the raw reference list remains unchanged.</remarks>
    public virtual IList<OntologyQualifiedName> PropertyQualifiedNames => CreateQualifiedNameList(JsonPropertyNames.Properties);
}

public partial class OntologyEntity
{
    /// <summary>
    /// Gets or sets the immediate base entity's composite name. Fabric resolves inheritance;
    /// no properties, bindings or relationships are copied by this setter.
    /// </summary>
    public virtual string? BaseEntityType
    {
        get => GetString(JsonPropertyNames.BaseEntityType);
        set => SetString(JsonPropertyNames.BaseEntityType, value);
    }

    /// <summary>Gets or sets the immediate base entity's qualified name.</summary>
    public virtual OntologyQualifiedName? BaseEntityTypeQualifiedName
    {
        get => GetQualifiedName(JsonPropertyNames.BaseEntityType);
        set => SetQualifiedName(JsonPropertyNames.BaseEntityType, value);
    }

    /// <summary>
    /// Gets the service-defined metadata fields pinned locally instead of inherited.
    /// Known fields are description, annotations and synonyms. The marker, not value equality,
    /// determines override intent.
    /// </summary>
    public virtual IList<string> OverriddenMetadataFields => CreateStringList(JsonPropertyNames.OverriddenMetadataFields);

    /// <summary>
    /// Removes one local metadata value and its override marker. Inheritance resolution remains
    /// service-owned; this method does not copy metadata from the base entity or promise an effective read view.
    /// </summary>
    /// <param name="fieldName">The wire metadata field: description, annotations, or synonyms.</param>
    /// <exception cref="ArgumentNullException"><paramref name="fieldName"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="fieldName"/> is not a supported metadata field.</exception>
    public void RevertMetadataOverride(string fieldName) => RevertMetadataOverrideCore(fieldName);

    /// <summary>Sets a local description and pins its inheritance override marker. Empty text is an explicit override.</summary>
    /// <param name="description">The local description, which may be empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="description"/> is null.</exception>
    public void OverrideDescription(string description) => OverrideDescriptionCore(description);

    /// <summary>Replaces local annotations with a copy and pins their override marker. An empty sequence authors an explicit empty override.</summary>
    /// <param name="annotations">The complete local annotation collection to copy.</param>
    /// <exception cref="ArgumentNullException"><paramref name="annotations"/> is null.</exception>
    /// <exception cref="ArgumentException">An annotation is null.</exception>
    public void OverrideAnnotations(IEnumerable<OntologyAnnotation> annotations) => OverrideAnnotationsCore(annotations);

    /// <summary>Replaces local synonyms and pins their override marker. An empty sequence authors an explicit empty override.</summary>
    /// <param name="synonyms">The complete local synonym collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="synonyms"/> is null.</exception>
    /// <exception cref="ArgumentException">A synonym is null.</exception>
    public void OverrideSynonyms(IEnumerable<string> synonyms) => OverrideSynonymsCore(synonyms);

    /// <summary>Gets a qualified-name editing view over <see cref="KeyProperties"/>.</summary>
    /// <remarks>Malformed string keys appear as default values; the raw key list remains unchanged.</remarks>
    public virtual IList<OntologyQualifiedName> KeyPropertyQualifiedNames => CreateQualifiedNameList(JsonPropertyNames.KeyProperties);

    /// <summary>Gets resource links attached to this entity. Known and future link variants remain in authored order.</summary>
    public virtual IList<OntologyResourceLink> ResourceLinks => CreateObjectList(JsonPropertyNames.ResourceLinks, OntologyResourceLink.Create);
}

public partial class OntologyEntityProperty
{
    /// <summary>
    /// Gets or sets the global reusable-property name. This references shared metadata, not a data type
    /// or binding. Fabric composes metadata and validates name matching.
    /// </summary>
    public virtual string? ReusableProperty
    {
        get => GetString(JsonPropertyNames.ReusableProperty);
        set => SetString(JsonPropertyNames.ReusableProperty, value);
    }

    /// <summary>Gets or sets the qualified ancestor-property reference for a local override.</summary>
    public virtual OntologyEntityPropertyReference? Redefines
    {
        get => GetObject(JsonPropertyNames.Redefines, node => new OntologyEntityPropertyReference(node));
        set => SetObject(JsonPropertyNames.Redefines, value);
    }

    /// <summary>Gets the service-defined metadata fields pinned locally instead of inherited.</summary>
    public virtual IList<string> OverriddenMetadataFields => CreateStringList(JsonPropertyNames.OverriddenMetadataFields);

    /// <summary>
    /// Removes one local metadata value and its override marker. The service composes the inherited
    /// value and minimizes redundant declarations. This method never removes the property or its binding.
    /// </summary>
    /// <param name="fieldName">The wire metadata field: description, annotations, or synonyms.</param>
    /// <exception cref="ArgumentNullException"><paramref name="fieldName"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="fieldName"/> is not a supported metadata field.</exception>
    public void RevertMetadataOverride(string fieldName) => RevertMetadataOverrideCore(fieldName);

    /// <summary>Sets a local description and pins its inheritance/reuse override marker. Empty text is an explicit override.</summary>
    /// <param name="description">The local description, which may be empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="description"/> is null.</exception>
    public void OverrideDescription(string description) => OverrideDescriptionCore(description);

    /// <summary>Replaces local annotations with a copy and pins their override marker. An empty sequence authors an explicit empty override.</summary>
    /// <param name="annotations">The complete local annotation collection to copy.</param>
    /// <exception cref="ArgumentNullException"><paramref name="annotations"/> is null.</exception>
    /// <exception cref="ArgumentException">An annotation is null.</exception>
    public void OverrideAnnotations(IEnumerable<OntologyAnnotation> annotations) => OverrideAnnotationsCore(annotations);

    /// <summary>Replaces local synonyms and pins their override marker. An empty sequence authors an explicit empty override.</summary>
    /// <param name="synonyms">The complete local synonym collection.</param>
    /// <exception cref="ArgumentNullException"><paramref name="synonyms"/> is null.</exception>
    /// <exception cref="ArgumentException">A synonym is null.</exception>
    public void OverrideSynonyms(IEnumerable<string> synonyms) => OverrideSynonymsCore(synonyms);

    /// <summary>
    /// Gets or sets the recursive logical type. Set <see cref="DataType"/> to <c>complex</c>
    /// when authoring this field. A known root must be a struct or time series.
    /// This setter does not rewrite the data type or the binding.
    /// The current local REST contract does not accept this newer engine-only field.
    /// </summary>
    public virtual OntologyComplexDataType? ComplexDataType
    {
        get => GetObject(JsonPropertyNames.ComplexDataType, OntologyComplexDataType.Create);
        set => SetObject(JsonPropertyNames.ComplexDataType, value);
    }
}

public partial class OntologyAdditionalBackingTable
{
    /// <summary>Gets annotations on the additional table binding.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));
}

public partial class OntologyEntityRelationship
{
    /// <summary>Gets or sets the optional, non-unique relationship label.</summary>
    public virtual string? Label
    {
        get => GetString(JsonPropertyNames.Label);
        set => SetString(JsonPropertyNames.Label, value);
    }
}

public partial class OntologyEntityRelationshipBackingConfiguration
{
    /// <summary>Gets annotations on this backing configuration.</summary>
    public virtual IList<OntologyAnnotation> Annotations =>
        CreateObjectList(JsonPropertyNames.Annotations, node => new OntologyAnnotation(node));

    internal static OntologyEntityRelationshipBackingConfiguration Create(JsonObject node) =>
        Discriminator.Read(node, JsonPropertyNames.Type,
            Discriminator.Read(node, JsonPropertyNames.BackingType, "relationship")) switch
        {
            "relationship" => new OntologyRelationshipBackingConfiguration(node),
            "table" => new OntologyTableBackingConfiguration(node),
            _ => new OntologyUnknownEntityRelationshipBackingConfiguration(node)
        };
}

/// <summary>Backs an entity relationship with one TMSL table relationship.</summary>
public sealed partial class OntologyRelationshipBackingConfiguration : OntologyEntityRelationshipBackingConfiguration
{
    /// <summary>Initializes a binding with <c>type: "relationship"</c>.</summary>
    public OntologyRelationshipBackingConfiguration() => Type = "relationship";

    internal OntologyRelationshipBackingConfiguration(JsonObject node) : base(node)
    {
    }
}

/// <summary>
/// Backs an entity relationship with a junction table and two table relationships.
/// The wire source is <c>table</c>, not the older draft's <c>source</c>.
/// </summary>
public sealed partial class OntologyTableBackingConfiguration : OntologyEntityRelationshipBackingConfiguration
{
    /// <summary>Initializes a binding with <c>type: "table"</c>.</summary>
    public OntologyTableBackingConfiguration() => Type = "table";

    internal OntologyTableBackingConfiguration(JsonObject node) : base(node)
    {
    }

    /// <summary>Gets or sets the junction table name.</summary>
    public string? Table
    {
        get => GetString(JsonPropertyNames.Table);
        set => SetString(JsonPropertyNames.Table, value);
    }
}

/// <summary>An unrecognized entity-relationship binding, retained without coercion to a known variant.</summary>
public sealed class OntologyUnknownEntityRelationshipBackingConfiguration : OntologyEntityRelationshipBackingConfiguration
{
    internal OntologyUnknownEntityRelationshipBackingConfiguration(JsonObject node) : base(node)
    {
    }
}
