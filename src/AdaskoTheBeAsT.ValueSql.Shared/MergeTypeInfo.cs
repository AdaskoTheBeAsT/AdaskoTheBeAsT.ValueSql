namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

/// <summary>
/// Cacheable, value-equatable model describing a type annotated with <c>[ValueSqlMerge]</c> (alongside <c>[ValueSqlTvp]</c>).
/// </summary>
public sealed record MergeTypeInfo
{
    public MergeTypeInfo(
        string namespaceName,
        string className,
        string typeReference,
        string prefixName,
        bool isPublic,
        string targetTable,
        string schema,
        string targetAlias,
        string sourceAlias,
        string parameterName,
        string tvpFullTypeName,
        EquatableArray<string> matchColumns,
        EquatableArray<string> updateColumns,
        EquatableArray<string> insertColumns,
        int operations,
        string? updateCondition,
        string? deleteCondition,
        bool outputAction,
        bool outputInserted,
        bool outputDeleted,
        bool hasEntityMapper)
    {
        NamespaceName = namespaceName;
        ClassName = className;
        TypeReference = typeReference;
        PrefixName = prefixName;
        IsPublic = isPublic;
        TargetTable = targetTable;
        Schema = schema;
        TargetAlias = targetAlias;
        SourceAlias = sourceAlias;
        ParameterName = parameterName;
        TvpFullTypeName = tvpFullTypeName;
        MatchColumns = matchColumns;
        UpdateColumns = updateColumns;
        InsertColumns = insertColumns;
        Operations = operations;
        UpdateCondition = updateCondition;
        DeleteCondition = deleteCondition;
        OutputAction = outputAction;
        OutputInserted = outputInserted;
        OutputDeleted = outputDeleted;
        HasEntityMapper = hasEntityMapper;
    }

    public string NamespaceName { get; }

    public string ClassName { get; }

    public string TypeReference { get; }

    public string PrefixName { get; }

    public bool IsPublic { get; }

    public string TvpMapperName => $"{PrefixName}TvpMapper";

    public string EntityMapperName => $"{PrefixName}Mapper";

    public string ExtensionClassName => $"{PrefixName}MergeExtensions";

    public string TargetTable { get; }

    public string Schema { get; }

    public string TargetAlias { get; }

    public string SourceAlias { get; }

    public string ParameterName { get; }

    public string TvpFullTypeName { get; }

    public EquatableArray<string> MatchColumns { get; }

    public EquatableArray<string> UpdateColumns { get; }

    public EquatableArray<string> InsertColumns { get; }

    public int Operations { get; }

    public string? UpdateCondition { get; }

    public string? DeleteCondition { get; }

    public bool OutputAction { get; }

    public bool OutputInserted { get; }

    public bool OutputDeleted { get; }

    public bool HasEntityMapper { get; }

    public bool HasOutput => OutputAction || OutputInserted || OutputDeleted;
}
