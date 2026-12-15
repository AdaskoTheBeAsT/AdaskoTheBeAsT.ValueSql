namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

/// <summary>
/// Cacheable, value-equatable model describing a type annotated with the mapper attribute.
/// All semantic extraction happens before this model is created, so the incremental
/// pipeline can skip regeneration when the model is unchanged.
/// </summary>
public sealed record MapperTypeInfo
{
    public MapperTypeInfo(
        string namespaceName,
        string className,
        EquatableArray<PropertyColumnInfo> properties,
        string? typeReference = null,
        string? mapperName = null,
        bool isPublic = true)
    {
        NamespaceName = namespaceName;
        ClassName = className;
        Properties = properties;
        TypeReference = string.IsNullOrEmpty(typeReference) ? className : typeReference!;
        MapperName = string.IsNullOrEmpty(mapperName) ? $"{className}Mapper" : mapperName!;
        IsPublic = isPublic;
    }

    /// <summary>
    /// Gets the containing namespace, or an empty string for the global namespace.
    /// </summary>
    public string NamespaceName { get; }

    public string ClassName { get; }

    /// <summary>
    /// Gets the fully-qualified type reference (e.g. <c>global::MyNs.Outer.Inner</c>).
    /// </summary>
    public string TypeReference { get; }

    /// <summary>
    /// Gets the generated mapper struct identifier (e.g. <c>ProductMapper</c> or <c>Outer_InnerMapper</c>).
    /// </summary>
    public string MapperName { get; }

    /// <summary>
    /// Gets a value indicating whether the target type is publicly accessible.
    /// </summary>
    public bool IsPublic { get; }

    public EquatableArray<PropertyColumnInfo> Properties { get; }
}
