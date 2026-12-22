using System.Collections.Generic;
using System.Text;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AdaskoTheBeAsT.ValueSql.SourceGenerator.Builders;

namespace AdaskoTheBeAsT.ValueSql.SqlServer;

/// <summary>
/// Generates SQL Server MERGE statements and zero-overhead extension methods.
/// </summary>
public static class SqlServerMergeGenerator
{
    private const string BlockOpenBrace = "        {";
    private const string BlockCloseBrace = "        }";
    private const string ReturnResultsStatement = "        return results;";

    private enum OutputShape
    {
        None,
        ActionOnly,
        Entity,
        ActionAndEntity,
        RawRows,
    }

    public static string Generate(MergeTypeInfo mergeType)
    {
        var mergeSql = GenerateMergeSql(
            mergeType.Schema,
            mergeType.TargetTable,
            mergeType.TargetAlias,
            mergeType.SourceAlias,
            mergeType.ParameterName,
            [.. mergeType.MatchColumns],
            [.. mergeType.UpdateColumns],
            [.. mergeType.InsertColumns],
            mergeType.Operations,
            mergeType.UpdateCondition,
            mergeType.DeleteCondition,
            mergeType.OutputAction,
            mergeType.OutputInserted,
            mergeType.OutputDeleted);

        var sb = new StringBuilder(3072);
        GenerateExtensionHeader(sb, mergeType, mergeSql);
        GenerateMergeAsyncMethod(sb, mergeType);
        sb.AppendLine();
        GenerateMergeSyncMethod(sb, mergeType);
        sb.AppendLine();
        GenerateEmptyHelper(sb, mergeType.TypeReference);
        sb.AppendLine("}");

        return sb.ToString();
    }

#pragma warning disable S107 // Public generator API preserves backwards-compatible flat signature
    public static string GenerateMergeSql(
        string schema,
        string targetTable,
        string targetAlias,
        string sourceAlias,
        string parameterName,
        IList<string> matchColumns,
        IList<string> updateColumns,
        IList<string> insertColumns,
        int operations,
        string? updateCondition,
        string? deleteCondition,
        bool outputAction,
        bool outputInserted,
        bool outputDeleted)
#pragma warning restore S107
    {
        var sb = new StringBuilder(512);
        var fullTableName = string.IsNullOrEmpty(schema) ? targetTable : $"{schema}.{targetTable}";

        sb.AppendInterpolatedLine($"MERGE INTO {fullTableName} AS {targetAlias}");
        sb.AppendInterpolatedLine($"USING {parameterName} AS {sourceAlias}");

        AppendOnClause(sb, targetAlias, sourceAlias, matchColumns);
        AppendUpdateClause(sb, targetAlias, sourceAlias, updateColumns, operations, updateCondition);
        AppendInsertClause(sb, sourceAlias, insertColumns, operations);
        AppendDeleteClause(sb, operations, deleteCondition);
        AppendOutputClause(sb, outputAction, outputInserted, outputDeleted);

        sb.Append(';');
        return sb.ToString();
    }

#pragma warning disable S107 // Public generator API preserves backwards-compatible flat signature
    public static string GenerateMergeExtensionClass(
        string namespaceName,
        string className,
        string entityType,
        string mergeSql,
        string tvpTypeName,
        string parameterName,
        bool generateAsync,
        bool generateSync,
        bool hasOutput,
        string? outputType)
#pragma warning restore S107
    {
        var mergeType = new MergeTypeInfo(
            namespaceName,
            className,
            entityType,
            className,
            isPublic: true,
            targetTable: className,
            schema: "dbo",
            targetAlias: "t",
            sourceAlias: "s",
            parameterName,
            tvpTypeName,
            new EquatableArray<string>([]),
            new EquatableArray<string>([]),
            new EquatableArray<string>([]),
            operations: 3,
            updateCondition: null,
            deleteCondition: null,
            outputAction: false,
            outputInserted: hasOutput,
            outputDeleted: false,
            hasEntityMapper: !string.IsNullOrEmpty(outputType));

        var sb = new StringBuilder(2048);
        GenerateExtensionHeader(sb, mergeType, mergeSql);

        if (generateAsync)
        {
            GenerateMergeAsyncMethod(sb, mergeType);
        }

        if (generateSync)
        {
            if (generateAsync)
            {
                sb.AppendLine();
            }

            GenerateMergeSyncMethod(sb, mergeType);
        }

        sb.AppendLine();
        GenerateEmptyHelper(sb, mergeType.TypeReference);
        sb.AppendLine("}");

        return sb.ToString();
    }

    private static void AppendOnClause(StringBuilder sb, string targetAlias, string sourceAlias, IList<string> matchColumns)
    {
        sb.Append("ON ");
        for (var i = 0; i < matchColumns.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(" AND ");
            }

            sb.AppendInterpolated($"{targetAlias}.{matchColumns[i]} = {sourceAlias}.{matchColumns[i]}");
        }

        sb.AppendLine();
    }

    private static void AppendUpdateClause(
        StringBuilder sb,
        string targetAlias,
        string sourceAlias,
        IList<string> updateColumns,
        int operations,
        string? updateCondition)
    {
        if ((operations & 2) == 0 || updateColumns.Count == 0)
        {
            return;
        }

        sb.Append("WHEN MATCHED");
        if (!string.IsNullOrEmpty(updateCondition))
        {
            sb.AppendInterpolated($" AND {updateCondition}");
        }

        sb.AppendLine(" THEN");
        sb.Append("    UPDATE SET ");
        for (var i = 0; i < updateColumns.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.AppendInterpolated($"{targetAlias}.{updateColumns[i]} = {sourceAlias}.{updateColumns[i]}");
        }

        sb.AppendLine();
    }

    private static void AppendInsertClause(StringBuilder sb, string sourceAlias, IList<string> insertColumns, int operations)
    {
        if ((operations & 1) == 0 || insertColumns.Count == 0)
        {
            return;
        }

        sb.AppendLine("WHEN NOT MATCHED BY TARGET THEN");
        sb.Append("    INSERT (");
        sb.Append(string.Join(", ", insertColumns));
        sb.Append(") VALUES (");
        for (var i = 0; i < insertColumns.Count; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }

            sb.AppendInterpolated($"{sourceAlias}.{insertColumns[i]}");
        }

        sb.Append(')');
        sb.AppendLine();
    }

    private static void AppendDeleteClause(StringBuilder sb, int operations, string? deleteCondition)
    {
        if ((operations & 4) == 0)
        {
            return;
        }

        sb.Append("WHEN NOT MATCHED BY SOURCE");
        if (!string.IsNullOrEmpty(deleteCondition))
        {
            sb.AppendInterpolated($" AND {deleteCondition}");
        }

        sb.AppendLine(" THEN");
        sb.AppendLine("    DELETE");
    }

    private static void AppendOutputClause(StringBuilder sb, bool outputAction, bool outputInserted, bool outputDeleted)
    {
        if (!outputAction && !outputInserted && !outputDeleted)
        {
            return;
        }

        sb.Append("OUTPUT ");
        var hasOutput = false;

        if (outputAction)
        {
            sb.Append("$action AS MergeAction");
            hasOutput = true;
        }

        if (outputInserted)
        {
            if (hasOutput)
            {
                sb.Append(", ");
            }

            sb.Append("INSERTED.*");
            hasOutput = true;
        }

        if (outputDeleted)
        {
            if (hasOutput)
            {
                sb.Append(", ");
            }

            sb.Append("DELETED.*");
        }

        sb.AppendLine();
    }

    private static void GenerateExtensionHeader(
        StringBuilder sb,
        MergeTypeInfo mergeType,
        string mergeSql)
    {
        var accessibility = mergeType.IsPublic ? "public" : "internal";

        sb.AppendLine("// <auto-generated/>");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable CS1591");
        sb.AppendLine();
        sb.AppendLine("using System;");
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine("using System.Data;");
        sb.AppendLine("using System.Threading;");
        sb.AppendLine("using System.Threading.Tasks;");
        sb.AppendLine("using Microsoft.Data.SqlClient;");
        sb.AppendLine();

        if (!string.IsNullOrEmpty(mergeType.NamespaceName))
        {
            sb.AppendInterpolatedLine($"namespace {mergeType.NamespaceName};");
            sb.AppendLine();
        }

        sb.AppendLine("/// <summary>");
        sb.AppendInterpolatedLine($"/// MERGE extension methods for {mergeType.ClassName}.");
        sb.AppendLine("/// </summary>");
        sb.AppendInterpolatedLine($"{accessibility} static class {mergeType.ExtensionClassName}");
        sb.AppendLine("{");
        sb.AppendLine("    public const string MergeSql = \"\"\"");
        sb.AppendInterpolatedLine($"        {mergeSql.Replace("\r\n", "\n").Replace("\n", "\n        ")}");
        sb.AppendLine("        \"\"\";");
        sb.AppendLine();
    }

    private static OutputShape ResolveOutputShape(MergeTypeInfo mergeType)
    {
        if (!mergeType.HasOutput)
        {
            return OutputShape.None;
        }

        if (mergeType.OutputAction && !mergeType.OutputInserted && !mergeType.OutputDeleted)
        {
            return OutputShape.ActionOnly;
        }

        if (mergeType.HasEntityMapper)
        {
            if (mergeType.OutputInserted && !mergeType.OutputDeleted && !mergeType.OutputAction)
            {
                return OutputShape.Entity;
            }

            if (mergeType.OutputDeleted && !mergeType.OutputInserted && !mergeType.OutputAction)
            {
                return OutputShape.Entity;
            }

            if (mergeType.OutputAction && (mergeType.OutputInserted ^ mergeType.OutputDeleted))
            {
                return OutputShape.ActionAndEntity;
            }
        }

        return OutputShape.RawRows;
    }

    private static string GetOutputElementType(MergeTypeInfo mergeType, OutputShape shape) =>
        shape switch
        {
            OutputShape.ActionOnly => "string",
            OutputShape.Entity => mergeType.TypeReference,
            OutputShape.ActionAndEntity => $"(string Action, {mergeType.TypeReference} Item)",
            OutputShape.RawRows => "object?[]",
            _ => "int",
        };

    private static void GenerateMergeAsyncMethod(StringBuilder sb, MergeTypeInfo mergeType)
    {
        var shape = ResolveOutputShape(mergeType);
        var hasOutput = shape != OutputShape.None;
        var elementType = GetOutputElementType(mergeType, shape);
        var returnType = hasOutput ? $"ValueTask<List<{elementType}>>" : "ValueTask<int>";
        var methodName = hasOutput ? "MergeWithOutputAsync" : "MergeAsync";
        var hasDelete = (mergeType.Operations & 4) != 0;

        sb.AppendLine("    /// <summary>");
        sb.AppendInterpolatedLine($"    /// Executes MERGE operation asynchronously for {mergeType.ClassName} items.");
        sb.AppendLine("    /// </summary>");
        sb.AppendInterpolatedLine($"    public static async {returnType} {methodName}(");
        sb.AppendLine("        this SqlConnection connection,");
        sb.AppendInterpolatedLine($"        IEnumerable<{mergeType.TypeReference}> items,");
        sb.AppendLine("        SqlTransaction? transaction = null,");
        sb.AppendLine("        int commandTimeout = 30,");
        sb.AppendLine("        CancellationToken ct = default)");
        sb.AppendLine("    {");
        sb.AppendLine("        var isEmpty = IsEmptyCollection(items, out var materialized);");
        if (!hasDelete)
        {
            sb.AppendLine("        if (isEmpty)");
            sb.AppendLine(BlockOpenBrace);
            sb.AppendLine(hasOutput ? $"            return new List<{elementType}>();" : "            return 0;");
            sb.AppendLine(BlockCloseBrace);
            sb.AppendLine();
        }

        sb.AppendInterpolatedLine($"        var mapper = default({mergeType.TvpMapperName});");
        sb.AppendLine("        await using var cmd = connection.CreateCommand();");
        sb.AppendLine("        cmd.CommandText = MergeSql;");
        sb.AppendLine("        cmd.CommandTimeout = commandTimeout;");
        sb.AppendLine("        cmd.Transaction = transaction;");
        sb.AppendLine();
        sb.AppendInterpolatedLine($"        var param = new SqlParameter(\"{mergeType.ParameterName}\", SqlDbType.Structured)");
        sb.AppendLine(BlockOpenBrace);
        sb.AppendInterpolatedLine($"            TypeName = \"{mergeType.TvpFullTypeName}\",");
        sb.AppendLine("            Value = isEmpty ? null : mapper.ToSqlDataRecords(materialized),");
        sb.AppendLine("        };");
        sb.AppendLine("        cmd.Parameters.Add(param);");
        sb.AppendLine();

        AppendAsyncExecution(sb, mergeType, shape, elementType);
        sb.AppendLine("    }");
    }

    private static void AppendAsyncExecution(
        StringBuilder sb,
        MergeTypeInfo mergeType,
        OutputShape shape,
        string elementType)
    {
        switch (shape)
        {
            case OutputShape.None:
                sb.AppendLine("        return await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);");
                break;

            case OutputShape.Entity:
                sb.AppendLine("        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleResult, ct).ConfigureAwait(false);");
                sb.AppendInterpolatedLine($"        var entityMapper = default({mergeType.EntityMapperName});");
                sb.AppendLine("        return await entityMapper.ReadAllWithOrdinalsAsync(reader, cancellationToken: ct).ConfigureAwait(false);");
                break;

            case OutputShape.ActionOnly:
                sb.AppendLine("        var results = new List<string>();");
                sb.AppendLine("        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct).ConfigureAwait(false);");
                sb.AppendLine("        while (await reader.ReadAsync(ct).ConfigureAwait(false))");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            results.Add(reader.GetString(0));");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;

            case OutputShape.ActionAndEntity:
                sb.AppendInterpolatedLine($"        var results = new List<{elementType}>();");
                sb.AppendLine("        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleResult, ct).ConfigureAwait(false);");
                sb.AppendInterpolatedLine($"        var entityMapper = default({mergeType.EntityMapperName});");
                sb.AppendInterpolatedLine($"        var ordinals = new {mergeType.EntityMapperName}.Ordinals(reader);");
                sb.AppendLine("        while (await reader.ReadAsync(ct).ConfigureAwait(false))");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            results.Add((reader.GetString(0), entityMapper.MapWithOrdinals(reader, in ordinals)));");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;

            default:
                sb.AppendLine("        var results = new List<object?[]>();");
                sb.AppendLine("        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SingleResult, ct).ConfigureAwait(false);");
                sb.AppendLine("        var fieldCount = reader.FieldCount;");
                sb.AppendLine("        while (await reader.ReadAsync(ct).ConfigureAwait(false))");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            var row = new object?[fieldCount];");
                sb.AppendLine("            reader.GetValues(row!);");
                sb.AppendLine("            results.Add(row);");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;
        }
    }

    private static void GenerateMergeSyncMethod(StringBuilder sb, MergeTypeInfo mergeType)
    {
        var shape = ResolveOutputShape(mergeType);
        var hasOutput = shape != OutputShape.None;
        var elementType = GetOutputElementType(mergeType, shape);
        var returnType = hasOutput ? $"List<{elementType}>" : "int";
        var methodName = hasOutput ? "MergeWithOutput" : "Merge";
        var hasDelete = (mergeType.Operations & 4) != 0;

        sb.AppendLine("    /// <summary>");
        sb.AppendInterpolatedLine($"    /// Executes MERGE operation synchronously for {mergeType.ClassName} items.");
        sb.AppendLine("    /// </summary>");
        sb.AppendInterpolatedLine($"    public static {returnType} {methodName}(");
        sb.AppendLine("        this SqlConnection connection,");
        sb.AppendInterpolatedLine($"        IEnumerable<{mergeType.TypeReference}> items,");
        sb.AppendLine("        SqlTransaction? transaction = null,");
        sb.AppendLine("        int commandTimeout = 30)");
        sb.AppendLine("    {");
        sb.AppendLine("        var isEmpty = IsEmptyCollection(items, out var materialized);");
        if (!hasDelete)
        {
            sb.AppendLine("        if (isEmpty)");
            sb.AppendLine(BlockOpenBrace);
            sb.AppendLine(hasOutput ? $"            return new List<{elementType}>();" : "            return 0;");
            sb.AppendLine(BlockCloseBrace);
            sb.AppendLine();
        }

        sb.AppendInterpolatedLine($"        var mapper = default({mergeType.TvpMapperName});");
        sb.AppendLine("        using var cmd = connection.CreateCommand();");
        sb.AppendLine("        cmd.CommandText = MergeSql;");
        sb.AppendLine("        cmd.CommandTimeout = commandTimeout;");
        sb.AppendLine("        cmd.Transaction = transaction;");
        sb.AppendLine();
        sb.AppendInterpolatedLine($"        var param = new SqlParameter(\"{mergeType.ParameterName}\", SqlDbType.Structured)");
        sb.AppendLine(BlockOpenBrace);
        sb.AppendInterpolatedLine($"            TypeName = \"{mergeType.TvpFullTypeName}\",");
        sb.AppendLine("            Value = isEmpty ? null : mapper.ToSqlDataRecords(materialized),");
        sb.AppendLine("        };");
        sb.AppendLine("        cmd.Parameters.Add(param);");
        sb.AppendLine();

        AppendSyncExecution(sb, mergeType, shape, elementType);
        sb.AppendLine("    }");
    }

    private static void AppendSyncExecution(
        StringBuilder sb,
        MergeTypeInfo mergeType,
        OutputShape shape,
        string elementType)
    {
        switch (shape)
        {
            case OutputShape.None:
                sb.AppendLine("        return cmd.ExecuteNonQuery();");
                break;

            case OutputShape.Entity:
                sb.AppendLine("        using var reader = cmd.ExecuteReader(CommandBehavior.SingleResult);");
                sb.AppendInterpolatedLine($"        var entityMapper = default({mergeType.EntityMapperName});");
                sb.AppendLine("        return entityMapper.ReadAllWithOrdinalsSync(reader);");
                break;

            case OutputShape.ActionOnly:
                sb.AppendLine("        var results = new List<string>();");
                sb.AppendLine("        using var reader = cmd.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult);");
                sb.AppendLine("        while (reader.Read())");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            results.Add(reader.GetString(0));");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;

            case OutputShape.ActionAndEntity:
                sb.AppendInterpolatedLine($"        var results = new List<{elementType}>();");
                sb.AppendLine("        using var reader = cmd.ExecuteReader(CommandBehavior.SingleResult);");
                sb.AppendInterpolatedLine($"        var entityMapper = default({mergeType.EntityMapperName});");
                sb.AppendInterpolatedLine($"        var ordinals = new {mergeType.EntityMapperName}.Ordinals(reader);");
                sb.AppendLine("        while (reader.Read())");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            results.Add((reader.GetString(0), entityMapper.MapWithOrdinals(reader, in ordinals)));");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;

            default:
                sb.AppendLine("        var results = new List<object?[]>();");
                sb.AppendLine("        using var reader = cmd.ExecuteReader(CommandBehavior.SingleResult);");
                sb.AppendLine("        var fieldCount = reader.FieldCount;");
                sb.AppendLine("        while (reader.Read())");
                sb.AppendLine(BlockOpenBrace);
                sb.AppendLine("            var row = new object?[fieldCount];");
                sb.AppendLine("            reader.GetValues(row!);");
                sb.AppendLine("            results.Add(row);");
                sb.AppendLine(BlockCloseBrace);
                sb.AppendLine();
                sb.AppendLine(ReturnResultsStatement);
                break;
        }
    }

    private static void GenerateEmptyHelper(StringBuilder sb, string typeReference)
    {
        sb.AppendInterpolatedLine($"    private static bool IsEmptyCollection(IEnumerable<{typeReference}> items, out IEnumerable<{typeReference}> materialized)");
        sb.AppendLine("    {");
        sb.AppendInterpolatedLine($"        if (items is ICollection<{typeReference}> collection)");
        sb.AppendLine(BlockOpenBrace);
        sb.AppendLine("            materialized = items;");
        sb.AppendLine("            return collection.Count == 0;");
        sb.AppendLine(BlockCloseBrace);
        sb.AppendLine();
        sb.AppendInterpolatedLine($"        if (items is IReadOnlyCollection<{typeReference}> readOnlyCollection)");
        sb.AppendLine(BlockOpenBrace);
        sb.AppendLine("            materialized = items;");
        sb.AppendLine("            return readOnlyCollection.Count == 0;");
        sb.AppendLine(BlockCloseBrace);
        sb.AppendLine();
        sb.AppendInterpolatedLine($"        var list = new List<{typeReference}>(items);");
        sb.AppendLine("        materialized = list;");
        sb.AppendLine("        return list.Count == 0;");
        sb.AppendLine("    }");
    }
}
