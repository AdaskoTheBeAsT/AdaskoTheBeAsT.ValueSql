using System;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class MergeGenerationTests
{
    private const string HintName = "Sample.StockMergeExtensions.g.cs";

    [Fact]
    public void Generate_ShouldUseUpsertDefaults_WhenOnlyTargetTableIsGiven()
    {
        const string expectedSql = """
                    MERGE INTO dbo.Stock AS t
                    USING @Items AS s
                    ON t.Sku = s.Sku
                    WHEN MATCHED THEN
                        UPDATE SET t.Quantity = s.Quantity, t.Warehouse_Code = s.Warehouse_Code
                    WHEN NOT MATCHED BY TARGET THEN
                        INSERT (Sku, Quantity, Warehouse_Code) VALUES (s.Sku, s.Quantity, s.Warehouse_Code)
                    ;
            """;

        var generated = Generate("\"Stock\"", withMapper: false);

        generated.Should().Contain(expectedSql.ReplaceLineEndings("\n"));
        generated.Should().Contain("public static async ValueTask<int> MergeAsync(");
        generated.Should().Contain("public static int Merge(");
        generated.Should().Contain("TypeName = \"sales.StockType\",");
    }

    [Fact]
    public void Generate_ShouldHonorEveryAttributeSetting()
    {
        const string arguments = """
            "Stock",
            Schema = "inventory",
            MatchColumns = new[] { "Sku", "Warehouse_Code", "" },
            UpdateColumns = new[] { "Quantity" },
            InsertColumns = new[] { "Sku", "Quantity" },
            Operations = MergeOperations.Sync,
            ParameterName = "@Rows",
            TargetAlias = "target",
            SourceAlias = "source",
            UpdateCondition = "target.Quantity <> source.Quantity",
            DeleteCondition = "target.Quantity = 0",
            OutputAction = true,
            OutputInserted = true,
            OutputDeleted = true
            """;
        const string expectedSql = """
                    MERGE INTO inventory.Stock AS target
                    USING @Rows AS source
                    ON target.Sku = source.Sku AND target.Warehouse_Code = source.Warehouse_Code
                    WHEN MATCHED AND target.Quantity <> source.Quantity THEN
                        UPDATE SET target.Quantity = source.Quantity
                    WHEN NOT MATCHED BY TARGET THEN
                        INSERT (Sku, Quantity) VALUES (source.Sku, source.Quantity)
                    WHEN NOT MATCHED BY SOURCE AND target.Quantity = 0 THEN
                        DELETE
                    OUTPUT $action AS MergeAction, INSERTED.*, DELETED.*
                    ;
            """;

        var generated = Generate(arguments, withMapper: true);

        generated.Should().Contain(expectedSql.ReplaceLineEndings("\n"));
        generated.Should().Contain("new SqlParameter(\"@Rows\", SqlDbType.Structured)");
        generated.Should().NotContain("if (isEmpty)", "an empty source must still delete rows");
    }

    [Theory]
    [InlineData("OutputAction = true", true, "string")]
    [InlineData("OutputInserted = true", true, "global::Sample.Stock")]
    [InlineData("OutputDeleted = true", true, "global::Sample.Stock")]
    [InlineData("OutputAction = true, OutputInserted = true", true, "(string Action, global::Sample.Stock Item)")]
    [InlineData("OutputAction = true, OutputDeleted = true", true, "(string Action, global::Sample.Stock Item)")]
    [InlineData("OutputInserted = true, OutputDeleted = true", true, "object?[]")]
    [InlineData("OutputInserted = true", false, "object?[]")]
    public void Generate_ShouldReturnTypedOutput_ForOutputSettings(string output, bool withMapper, string elementType)
    {
        var generated = Generate($"\"Stock\", {output}", withMapper);

        generated.Should().Contain($"public static async ValueTask<List<{elementType}>> MergeWithOutputAsync(");
        generated.Should().Contain($"public static List<{elementType}> MergeWithOutput(");
        generated.Should().Contain($"return new List<{elementType}>();");
    }

    [Fact]
    public void Generate_ShouldFallBackToDefaults_WhenArgumentsAreNull()
    {
        var generated = Generate("null!, MatchColumns = null!", withMapper: false);

        generated.Should().Contain("MERGE INTO dbo.Stock AS t");
        generated.Should().Contain("ON t.Sku = s.Sku");
    }

    [Fact]
    public void Generate_ShouldSkipMerge_WhenTvpAttributeIsMissing()
    {
        const string source = """
            [AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMerge("Stock")]
            public sealed class Stock
            {
                public int Id { get; set; }
            }
            """;

        GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .HintNames.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ShouldOmitNamespace_AndKeepInternalAccessibility()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            [ValueSqlTvp("StockType")]
            [ValueSqlMerge("Stock")]
            internal sealed class Stock
            {
                public int Id { get; set; }
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("StockMergeExtensions.g.cs");

        generated.Should().NotContain("namespace ");
        generated.Should().Contain("internal static class StockMergeExtensions");
        generated.Should().Contain("TypeName = \"StockType\",");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void GenerateMergeExtensionClass_ShouldEmitRequestedMethods(bool generateAsync, bool generateSync)
    {
        var generated = SqlServerMergeGenerator.GenerateMergeExtensionClass(
            "Sample",
            "Stock",
            "global::Sample.Stock",
            "MERGE INTO dbo.Stock AS t;",
            "dbo.StockType",
            "@Items",
            generateAsync,
            generateSync,
            hasOutput: false,
            outputType: null);

        generated.Contains("ValueTask<int> MergeAsync(", StringComparison.Ordinal).Should().Be(generateAsync);
        generated.Contains("static int Merge(", StringComparison.Ordinal).Should().Be(generateSync);
        generated.Should().Contain("MERGE INTO dbo.Stock AS t;");
    }

    [Theory]
    [InlineData(null, "List<object?[]> MergeWithOutput(")]
    [InlineData("Stock", "List<global::Sample.Stock> MergeWithOutput(")]
    public void GenerateMergeExtensionClass_ShouldUseEntityMapper_OnlyWhenOutputTypeIsGiven(
        string? outputType,
        string expected)
    {
        var generated = SqlServerMergeGenerator.GenerateMergeExtensionClass(
            "Sample",
            "Stock",
            "global::Sample.Stock",
            "MERGE INTO dbo.Stock AS t;",
            "dbo.StockType",
            "@Items",
            generateAsync: false,
            generateSync: true,
            hasOutput: true,
            outputType);

        generated.Should().Contain(expected);
    }

    [Theory]
    [InlineData(0, false, false, false)]
    [InlineData(1, true, false, false)]
    [InlineData(2, false, true, false)]
    [InlineData(4, false, false, true)]
    [InlineData(7, true, true, true)]
    public void GenerateMergeSql_ShouldIncludeOnlyRequestedOperations(
        int operations,
        bool expectsInsert,
        bool expectsUpdate,
        bool expectsDelete)
    {
        var sql = SqlServerMergeGenerator.GenerateMergeSql(
            schema: string.Empty,
            "Stock",
            "t",
            "s",
            "@Items",
            ["Id"],
            ["Name"],
            ["Id", "Name"],
            operations,
            updateCondition: null,
            deleteCondition: null,
            outputAction: false,
            outputInserted: false,
            outputDeleted: false);

        sql.Should().StartWith("MERGE INTO Stock AS t");
        sql.Should().EndWith(";");
        sql.Contains("INSERT (", StringComparison.Ordinal).Should().Be(expectsInsert);
        sql.Contains("UPDATE SET", StringComparison.Ordinal).Should().Be(expectsUpdate);
        sql.Contains("DELETE", StringComparison.Ordinal).Should().Be(expectsDelete);
    }

    private static string Generate(string mergeArguments, bool withMapper)
    {
        var mapperAttribute = withMapper ? "[ValueSqlMapper]" : string.Empty;
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            {{mapperAttribute}}
            [ValueSqlTvp("sales.StockType")]
            [ValueSqlMerge({{mergeArguments}})]
            public sealed class Stock
            {
                public string Sku { get; set; } = string.Empty;

                public int Quantity { get; set; }

                [ValueSqlColumn("Warehouse_Code")]
                public string Warehouse { get; set; } = string.Empty;
            }
            """;

        return GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource(HintName)
            .ReplaceLineEndings("\n");
    }
}
