namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

/// <summary>
/// Cacheable, value-equatable model describing a type annotated with <c>[ValueSqlTvp]</c>.
/// </summary>
public sealed record TvpTypeInfo
{
#pragma warning disable S107 // Flat cacheable incremental-generator model preserves public constructor contract
    public TvpTypeInfo(
        string namespaceName,
        string className,
        string typeReference,
        string prefixName,
        bool isPublic,
        string sqlTypeName,
        string? schema,
        int generationMode,
        bool generateValidator,
        EquatableArray<PropertyColumnInfo> properties)
#pragma warning restore S107
    {
        NamespaceName = namespaceName;
        ClassName = className;
        TypeReference = typeReference;
        PrefixName = prefixName;
        IsPublic = isPublic;
        SqlTypeName = sqlTypeName;
        Schema = schema;
        GenerationMode = generationMode;
        GenerateValidator = generateValidator;
        Properties = properties;
    }

    public string NamespaceName { get; }

    public string ClassName { get; }

    public string TypeReference { get; }

    public string PrefixName { get; }

    public bool IsPublic { get; }

    public string SqlTypeName { get; }

    public string? Schema { get; }

#pragma warning disable S2325 // SonarCloud false positive on record expression-bodied properties accessing instance members
    public string FullSqlTypeName => string.IsNullOrEmpty(Schema) ? SqlTypeName : $"{Schema}.{SqlTypeName}";

    public string MapperName => $"{PrefixName}TvpMapper";

    public string DataReaderName => $"{PrefixName}TvpDataReader";

    public string ValidatorName => $"{PrefixName}TvpValidator";
#pragma warning restore S2325

    public int GenerationMode { get; }

    public bool GenerateValidator { get; }

    public EquatableArray<PropertyColumnInfo> Properties { get; }
}
