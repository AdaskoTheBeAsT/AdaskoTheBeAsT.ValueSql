using System;
using System.Globalization;
using System.Linq;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class TvpGenerationTests
{
    private const string RecordInterface = "IValueSqlTvpMapperFast<global::Sample.Line>";
    private const string ReaderInterface = "IValueSqlTvpMapper<global::Sample.Line>";

    [Theory]
    [InlineData("SqlDataRecord", true, false)]
    [InlineData("DbDataReader", false, true)]
    [InlineData("Both", true, true)]
    public void Generate_ShouldEmitImplementations_ForGenerationMode(
        string generationMode,
        bool expectsRecords,
        bool expectsReader)
    {
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp("dbo.LineType", GenerationMode = TvpGenerationMode.{{generationMode}})]
            public sealed class Line
            {
                public int Id { get; set; }

                [ValueSqlIgnore]
                public string Ignored { get; set; } = string.Empty;

                public string WriteOnly
                {
                    set => Ignored = value;
                }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().Equal("Sample.LineTvpMapper.g.cs");
        var generated = result.GetSource("Sample.LineTvpMapper.g.cs");
        generated.Contains(RecordInterface, StringComparison.Ordinal).Should().Be(expectsRecords);
        generated.Contains("public void FillRecord(", StringComparison.Ordinal).Should().Be(expectsRecords);
        generated.Contains(ReaderInterface, StringComparison.Ordinal).Should().Be(expectsReader);
        generated.Contains("internal sealed class LineTvpDataReader : DbDataReader", StringComparison.Ordinal).Should().Be(expectsReader);
        generated.Should().NotContain("Ignored");
        generated.Should().NotContain("WriteOnly");
    }

    [Theory]
    [InlineData("\"LineType\"", "LineType")]
    [InlineData("\"sales.LineType\"", "sales.LineType")]
    [InlineData("\"LineType\", Schema = \"archive\"", "archive.LineType")]
    [InlineData("\"sales.LineType\", Schema = \"archive\"", "archive.LineType")]
    [InlineData("\"sales.LineType\", Schema = \"\"", "sales.LineType")]
    public void Generate_ShouldResolveSqlTypeName_FromAttribute(string attributeArguments, string expected)
    {
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp({{attributeArguments}})]
            public sealed class Line
            {
                public int Id { get; set; }
            }
            """;

        GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.LineTvpMapper.g.cs")
            .Should().Contain($"public string SqlTypeName => \"{expected}\";");
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("null!")]
    public void Generate_ShouldSkipType_WhenSqlTypeNameIsMissing(string typeName)
    {
        var source = $$"""
            [AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlTvp({{typeName}})]
            public sealed class Line
            {
                public int Id { get; set; }
            }
            """;

        GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .HintNames.Should().BeEmpty();
    }

    [Fact]
    public void Generate_ShouldReadPositionalRecordProperties_AndHonorParameterAttributes()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            [ValueSqlTvp("dbo.LineType", GenerationMode = TvpGenerationMode.Both)]
            internal readonly record struct Line(
                int Id,
                [ValueSqlColumn("Line_Name", Length = 50)] string Name,
                [ValueSqlIgnore] string Note);
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().Equal("LineTvpMapper.g.cs");
        var generated = result.GetSource("LineTvpMapper.g.cs");
        generated.Should().Contain("internal readonly struct LineTvpMapper");
        generated.Should().Contain("new SqlMetaData(\"Line_Name\", SqlDbType.NVarChar, 50)");
        generated.Should().NotContain("Note");
    }

    [Fact]
    public void Generate_ShouldEmitCompilableValidator_WhenRequested()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample
            {
                [ValueSqlTvp("LineType", GenerateValidator = true)]
                public sealed class Line
                {
                    public int Id { get; set; }

                    public string? Name { get; set; }
                }
            }

            [ValueSqlTvp("sales.GlobalType", GenerateValidator = true)]
            public sealed class GlobalLine
            {
                public int Id { get; set; }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().BeEquivalentTo(
            "Sample.LineTvpMapper.g.cs",
            "Sample.LineTvpValidator.g.cs",
            "GlobalLineTvpMapper.g.cs",
            "GlobalLineTvpValidator.g.cs");
        var validator = result.GetSource("Sample.LineTvpValidator.g.cs");
        validator.Should().Contain("(\"Id\", \"INT\", false),");
        validator.Should().Contain("(\"Name\", \"NVARCHAR(4000)\", true)");
        validator.Should().Contain("TYPE_ID('[dbo].[LineType]')");
        result.GetSource("GlobalLineTvpValidator.g.cs").Should().Contain("TYPE_ID('[sales].[GlobalType]')");
    }

    [Theory]
    [InlineData(16, false)]
    [InlineData(17, true)]
    public void Generate_ShouldSwitchToFrozenOrdinalLookup_ForWideTypes(int columnCount, bool expectsFrozenLookup)
    {
        var properties = string.Join(
            '\n',
            Enumerable.Range(0, columnCount).Select(static i => string.Create(CultureInfo.InvariantCulture, $"public int Column{i} {{ get; set; }}")));
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp("dbo.WideType", GenerationMode = TvpGenerationMode.DbDataReader)]
            public sealed class Wide
            {
                {{properties}}
            }

            public static class Probe
            {
                public static int[] Run()
                {
                    using var reader = default(WideTvpMapper).ToDataReader([new Wide()]);
                    return [reader.GetOrdinal("COLUMN3"), reader.GetOrdinal("missing")];
                }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken);

        result.Execute("Sample.Probe", "Run", TestContext.Current.CancellationToken)
            .Should().BeEquivalentTo(new[] { 3, -1 }, static o => o.WithStrictOrdering());
        result.GetSource("Sample.WideTvpMapper.g.cs")
            .Contains("FrozenDictionary<string, int> OrdinalLookup", StringComparison.Ordinal)
            .Should().Be(expectsFrozenLookup);
    }
}
