using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace AdaskoTheBeAsT.ValueSql.SqlServer;

public sealed class SqlServerValueSqlSourceGenerator
    : ValueSqlSourceGeneratorBase
{
    private const string ValueSqlTvpAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlTvpAttribute";
    private const string ValueSqlMergeAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMergeAttribute";
    private const string ValueSqlMapperAttributeMetadataName = "AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMapperAttribute";

    public SqlServerValueSqlSourceGenerator()
        : base(new SqlServerSourceGenerationHelper())
    {
    }

    public override void Initialize(IncrementalGeneratorInitializationContext context)
    {
        base.Initialize(context);

        var tvpTypes = context.SyntaxProvider.ForAttributeWithMetadataName(
                ValueSqlTvpAttributeMetadataName,
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, token) => ExtractTvpType(ctx, token))
            .Where(static t => t is not null);

        context.RegisterSourceOutput(
            tvpTypes,
            static (spc, tvpType) =>
            {
                if (tvpType is not null)
                {
                    SqlServerSourceGenerationHelper.GenerateTvp(spc, tvpType);
                }
            });

        var mergeTypes = context.SyntaxProvider.ForAttributeWithMetadataName(
                ValueSqlMergeAttributeMetadataName,
                predicate: static (node, _) => node is TypeDeclarationSyntax,
                transform: static (ctx, token) => ExtractMergeType(ctx, token))
            .Where(static m => m is not null);

        context.RegisterSourceOutput(
            mergeTypes,
            static (spc, mergeType) =>
            {
                if (mergeType is not null)
                {
                    SqlServerSourceGenerationHelper.GenerateMerge(spc, mergeType);
                }
            });
    }

    private static TvpTypeInfo? ExtractTvpType(
        GeneratorAttributeSyntaxContext context,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol || context.Attributes.Length == 0)
        {
            return null;
        }

        var tvpAttr = context.Attributes[0];
        var (schema, typeName) = ExtractTvpTypeNameAndSchema(tvpAttr);
        if (string.IsNullOrEmpty(typeName))
        {
            return null;
        }

        var generationMode = 0;
        var generateValidator = false;
        foreach (var named in tvpAttr.NamedArguments)
        {
            switch (named.Key)
            {
                case "GenerationMode" when named.Value.Value is int mode:
                    generationMode = mode;
                    break;
                case "GenerateValidator" when named.Value.Value is bool genVal:
                    generateValidator = genVal;
                    break;
                default:
                    break;
            }
        }

        var properties = ExtractPropertiesForType(
            typeSymbol,
            context.SemanticModel.Compilation,
            includeConstructorParameters: false);

        var namespaceName = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString();

        return new TvpTypeInfo(
            namespaceName,
            typeSymbol.Name,
            GetFullyQualifiedTypeReference(typeSymbol),
            BuildNestedSafePrefix(typeSymbol),
            IsEffectivelyPublic(typeSymbol),
            typeName,
            schema,
            generationMode,
            generateValidator,
            new EquatableArray<PropertyColumnInfo>(properties));
    }

    private static MergeTypeInfo? ExtractMergeType(
        GeneratorAttributeSyntaxContext context,
        CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        if (context.TargetSymbol is not INamedTypeSymbol typeSymbol || context.Attributes.Length == 0)
        {
            return null;
        }

        var compilation = context.SemanticModel.Compilation;
        var tvpAttr = FindAttribute(typeSymbol, compilation, ValueSqlTvpAttributeMetadataName);
        if (tvpAttr is null)
        {
            return null;
        }

        var (tvpSchema, tvpTypeName) = ExtractTvpTypeNameAndSchema(tvpAttr);
        var tvpFullTypeName = string.IsNullOrEmpty(tvpSchema) ? tvpTypeName : $"{tvpSchema}.{tvpTypeName}";

        var mergeAttr = context.Attributes[0];
        var targetTable = mergeAttr.ConstructorArguments.Length > 0 && mergeAttr.ConstructorArguments[0].Value is string table
            ? table
            : typeSymbol.Name;

        var properties = ExtractPropertiesForType(typeSymbol, compilation, includeConstructorParameters: false);
        var mergeSettings = ExtractMergeSettings(mergeAttr);
        var (matchColumns, updateColumns, insertColumns) = ResolveMergeColumns(properties, mergeSettings);
        var hasEntityMapper = FindAttribute(typeSymbol, compilation, ValueSqlMapperAttributeMetadataName) is not null;

        var namespaceName = typeSymbol.ContainingNamespace.IsGlobalNamespace
            ? string.Empty
            : typeSymbol.ContainingNamespace.ToDisplayString();

        return new MergeTypeInfo(
            namespaceName,
            typeSymbol.Name,
            GetFullyQualifiedTypeReference(typeSymbol),
            BuildNestedSafePrefix(typeSymbol),
            IsEffectivelyPublic(typeSymbol),
            targetTable,
            mergeSettings.Schema,
            mergeSettings.TargetAlias,
            mergeSettings.SourceAlias,
            mergeSettings.ParameterName,
            tvpFullTypeName,
            new EquatableArray<string>(matchColumns),
            new EquatableArray<string>(updateColumns),
            new EquatableArray<string>(insertColumns),
            mergeSettings.Operations,
            mergeSettings.UpdateCondition,
            mergeSettings.DeleteCondition,
            mergeSettings.OutputAction,
            mergeSettings.OutputInserted,
            mergeSettings.OutputDeleted,
            hasEntityMapper);
    }

    private static AttributeData? FindAttribute(
        INamedTypeSymbol typeSymbol,
        Compilation compilation,
        string metadataName)
    {
        var attrSymbol = compilation.GetTypeByMetadataName(metadataName);
        if (attrSymbol is null)
        {
            return null;
        }

        return typeSymbol.GetAttributes()
            .FirstOrDefault(a => SymbolEqualityComparer.Default.Equals(a.AttributeClass, attrSymbol));
    }

    private static (string[] Match, string[] Update, string[] Insert) ResolveMergeColumns(
        PropertyColumnInfo[] properties,
        MergeSettings settings)
    {
        var allColumnNames = properties.Select(static p => p.ColumnName ?? p.PropertyName).ToArray();
        string[] matchColumns;
        if (settings.MatchColumns.Length > 0)
        {
            matchColumns = settings.MatchColumns;
        }
        else if (allColumnNames.Length > 0)
        {
            matchColumns = [allColumnNames[0]];
        }
        else
        {
            matchColumns = [];
        }

        var matchSet = new HashSet<string>(matchColumns, StringComparer.OrdinalIgnoreCase);
        var updateColumns = settings.UpdateColumns.Length > 0
            ? settings.UpdateColumns
            : allColumnNames.Where(c => !matchSet.Contains(c)).ToArray();

        var insertColumns = settings.InsertColumns.Length > 0
            ? settings.InsertColumns
            : allColumnNames;

        return (matchColumns, updateColumns, insertColumns);
    }

    private static (string? Schema, string TypeName) ExtractTvpTypeNameAndSchema(AttributeData tvpAttr)
    {
        var rawTypeName = tvpAttr.ConstructorArguments.Length > 0 && tvpAttr.ConstructorArguments[0].Value is string name
            ? name
            : string.Empty;

        string? explicitSchema = null;
        foreach (var named in tvpAttr.NamedArguments)
        {
            if (string.Equals(named.Key, "Schema", StringComparison.Ordinal) && named.Value.Value is string s && !string.IsNullOrEmpty(s))
            {
                explicitSchema = s;
            }
        }

        var dotIndex = rawTypeName.IndexOf('.');
        if (dotIndex > 0)
        {
            var parsedSchema = rawTypeName.Substring(0, dotIndex);
            var parsedType = rawTypeName.Substring(dotIndex + 1);
            return (explicitSchema ?? parsedSchema, parsedType);
        }

        return (explicitSchema, rawTypeName);
    }

    private static MergeSettings ExtractMergeSettings(AttributeData mergeAttr)
    {
        var settings = new MergeSettings();

        foreach (var named in mergeAttr.NamedArguments)
        {
            switch (named.Key)
            {
                case "Schema" when named.Value.Value is string schema:
                    settings.Schema = schema;
                    break;
                case "MatchColumns":
                    settings.MatchColumns = ExtractStringArray(named.Value);
                    break;
                case "UpdateColumns":
                    settings.UpdateColumns = ExtractStringArray(named.Value);
                    break;
                case "InsertColumns":
                    settings.InsertColumns = ExtractStringArray(named.Value);
                    break;
                case "Operations" when named.Value.Value is int ops:
                    settings.Operations = ops;
                    break;
                case "OutputInserted" when named.Value.Value is bool outIns:
                    settings.OutputInserted = outIns;
                    break;
                case "OutputDeleted" when named.Value.Value is bool outDel:
                    settings.OutputDeleted = outDel;
                    break;
                case "OutputAction" when named.Value.Value is bool outAct:
                    settings.OutputAction = outAct;
                    break;
                case "ParameterName" when named.Value.Value is string paramName:
                    settings.ParameterName = paramName;
                    break;
                case "TargetAlias" when named.Value.Value is string targetAlias:
                    settings.TargetAlias = targetAlias;
                    break;
                case "SourceAlias" when named.Value.Value is string sourceAlias:
                    settings.SourceAlias = sourceAlias;
                    break;
                case "UpdateCondition" when named.Value.Value is string updCond:
                    settings.UpdateCondition = updCond;
                    break;
                case "DeleteCondition" when named.Value.Value is string delCond:
                    settings.DeleteCondition = delCond;
                    break;
                default:
                    break;
            }
        }

        return settings;
    }

    private static string[] ExtractStringArray(TypedConstant constant)
    {
        if (constant.Kind != TypedConstantKind.Array || constant.IsNull)
        {
            return [];
        }

        var values = new List<string>(constant.Values.Length);
        foreach (var item in constant.Values)
        {
            if (item.Value is string { Length: > 0 } str)
            {
                values.Add(str);
            }
        }

        return values.ToArray();
    }

    private struct MergeSettings
    {
        public string Schema;
        public string[] MatchColumns;
        public string[] UpdateColumns;
        public string[] InsertColumns;
        public int Operations;
        public bool OutputInserted;
        public bool OutputDeleted;
        public bool OutputAction;
        public string ParameterName;
        public string TargetAlias;
        public string SourceAlias;
        public string? UpdateCondition;
        public string? DeleteCondition;

        public MergeSettings()
        {
            Schema = "dbo";
            MatchColumns = [];
            UpdateColumns = [];
            InsertColumns = [];
            Operations = 3; // Upsert
            OutputInserted = false;
            OutputDeleted = false;
            OutputAction = false;
            ParameterName = "@Items";
            TargetAlias = "t";
            SourceAlias = "s";
            UpdateCondition = null;
            DeleteCondition = null;
        }
    }
}
