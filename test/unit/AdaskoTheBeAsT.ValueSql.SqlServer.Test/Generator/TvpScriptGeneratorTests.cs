using System;
using System.Collections.Generic;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class TvpScriptGeneratorTests
{
    private const string DropStatement = "DROP TYPE [sales].[LineType];";

    [Theory]
    [InlineData("int", "INT")]
    [InlineData("System.UInt16", "INT")]
    [InlineData("long", "BIGINT")]
    [InlineData("uint", "BIGINT")]
    [InlineData("short", "SMALLINT")]
    [InlineData("sbyte", "SMALLINT")]
    [InlineData("byte", "TINYINT")]
    [InlineData("ulong", "DECIMAL(20,0)")]
    [InlineData("bool", "BIT")]
    [InlineData("double", "FLOAT")]
    [InlineData("float", "REAL")]
    [InlineData("global::System.Guid", "UNIQUEIDENTIFIER")]
    [InlineData("global::System.DateOnly", "DATE")]
    [InlineData("global::System.TimeOnly", "TIME(7)")]
    [InlineData("global::System.TimeSpan", "TIME(7)")]
    [InlineData("global::System.DateTime", "DATETIME2(7)")]
    [InlineData("global::System.DateTimeOffset", "DATETIMEOFFSET(7)")]
    [InlineData("decimal", "DECIMAL(18,4)")]
    [InlineData("string", "NVARCHAR(4000)")]
    [InlineData("byte[]", "VARBINARY(MAX)")]
    [InlineData("global::Sample.Money", "NVARCHAR(MAX)")]
    public void GenerateMigrationScript_ShouldMapClrType_ToSqlColumn(string clrType, string sqlType)
    {
        var script = GenerateScript([Column("Value", clrType)]);

        script.Should().Contain($"        [Value] {sqlType} NOT NULL");
    }

    [Theory]
    [InlineData("string", -1, "NVARCHAR(MAX)")]
    [InlineData("string", 40, "NVARCHAR(40)")]
    [InlineData("byte[]", -1, "VARBINARY(MAX)")]
    [InlineData("byte[]", 32, "VARBINARY(32)")]
    public void GenerateMigrationScript_ShouldUseColumnLength(string clrType, int length, string sqlType)
    {
        var column = new PropertyColumnInfo("Value", clrType, "Value", ordinal: null, isNullable: true, length);

        GenerateScript([column]).Should().Contain($"        [Value] {sqlType} NULL");
    }

    [Theory]
    [InlineData("date", "DATE")]
    [InlineData("datetime", "DATETIME")]
    [InlineData("smalldatetime", "SMALLDATETIME")]
    [InlineData("datetime2", "DATETIME2(3)")]
    public void GenerateMigrationScript_ShouldHonorExplicitSqlType_ForDateTime(string explicitType, string sqlType)
    {
        var column = new PropertyColumnInfo(
            "Value",
            "global::System.DateTime",
            "Value",
            ordinal: null,
            isNullable: false,
            sqlType: explicitType,
            dateTimePrecision: 3);

        GenerateScript([column]).Should().Contain($"        [Value] {sqlType} NOT NULL");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerateMigrationScript_ShouldDropChangedType_OnlyWhenRequested(bool includeDropIfDifferent)
    {
        var script = SqlServerTvpScriptGenerator.GenerateMigrationScript(
            "sales",
            "LineType",
            [Column("Id", "int"), Column("Name", "string")],
            includeDropIfDifferent);

        script.Should().Contain("TVP Migration Script: sales.LineType");
        script.Should().Contain("CREATE TYPE [sales].[LineType] AS TABLE");
        script.Should().Contain("        [Id] INT NOT NULL,");
        script.TrimEnd().Should().EndWith("GO");
        script.Contains(DropStatement, StringComparison.Ordinal).Should().Be(includeDropIfDifferent);
    }

    [Fact]
    public void GenerateMigrationScript_ShouldDefaultToDboSchema()
    {
        var script = SqlServerTvpScriptGenerator.GenerateMigrationScript(string.Empty, "LineType", [Column("Id", "int")]);

        script.Should().Contain("TVP Migration Script: LineType");
        script.Should().Contain("CREATE TYPE [dbo].[LineType] AS TABLE");
    }

    [Theory]
    [InlineData("", "dbo")]
    [InlineData("sales", "sales")]
    public void GenerateComparisonQuery_ShouldFilterBySchemaAndTypeName(string schema, string expectedSchema)
    {
        var query = SqlServerTvpScriptGenerator.GenerateComparisonQuery(schema, "LineType");

        query.Should().Contain($"WHERE s.name = '{expectedSchema}' AND tt.name = 'LineType'");
        query.Should().EndWith("ORDER BY c.column_id;");
    }

    [Fact]
    public void GenerateValidationClass_ShouldDescribeExpectedColumns()
    {
        var generated = SqlServerTvpScriptGenerator.GenerateValidationClass(
            "Sample",
            "Line",
            schema: string.Empty,
            "LineType",
            [Column("Id", "int"), new PropertyColumnInfo("Name", "string?", "Line_Name", ordinal: null, isNullable: true)]);

        generated.Should().Contain("namespace Sample;");
        generated.Should().Contain("public static class LineTvpValidator");
        generated.Should().Contain("(\"Id\", \"INT\", false),");
        generated.Should().Contain("(\"Line_Name\", \"NVARCHAR(4000)\", true)");
        generated.Should().Contain("TYPE_ID('[dbo].[LineType]')");
        generated.Should().MatchRegex("ExpectedHash => \"[0-9A-F]{16}\";");
    }

    [Fact]
    public void ExpectedHash_ShouldDiffer_WhenColumnTypeChanges()
    {
        string[] clrTypes =
        [
            "int", "long", "short", "byte", "bool", "string", "decimal", "double", "float", "System.DateTime",
            "System.DateTimeOffset", "System.Guid", "byte[]", "System.TimeSpan", "System.DateOnly", "Sample.Unknown",
        ];

        var hashes = clrTypes.Select(static clrType => GetExpectedHash(Column("Value", clrType))).ToArray();

        hashes.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData("int", "System.Int32")]
    [InlineData("byte[]", "System.Byte[]")]
    [InlineData("System.TimeOnly", "TimeOnly")]
    [InlineData("System.TimeOnly", "System.TimeSpan")]
    public void ExpectedHash_ShouldMatch_ForEquivalentTypeNames(string first, string second)
    {
        GetExpectedHash(Column("Value", first)).Should().Be(GetExpectedHash(Column("Value", second)));
    }

    [Theory]
    [InlineData("string", -1)]
    [InlineData("string", 40)]
    [InlineData("byte[]", 32)]
    public void ExpectedHash_ShouldDependOnLength(string clrType, int length)
    {
        var column = new PropertyColumnInfo("Value", clrType, "Value", ordinal: null, isNullable: false, length);

        GetExpectedHash(column).Should().NotBe(GetExpectedHash(Column("Value", clrType)));
    }

    private static PropertyColumnInfo Column(string name, string clrType)
        => new(name, clrType, name, ordinal: null, isNullable: false);

    private static string GenerateScript(IList<PropertyColumnInfo> columns)
        => SqlServerTvpScriptGenerator.GenerateMigrationScript("dbo", "ItemType", columns);

    private static string GetExpectedHash(PropertyColumnInfo column)
    {
        const string marker = "DECLARE @ExpectedHash NVARCHAR(64) = '";
        var script = GenerateScript([column]);
        var hashOnwards = script.AsSpan(script.IndexOf(marker, StringComparison.Ordinal) + marker.Length);
        return hashOnwards[..hashOnwards.IndexOf('\'')].ToString();
    }
}
