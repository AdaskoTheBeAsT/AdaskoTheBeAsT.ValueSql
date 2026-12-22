using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class OrdinalsGenerationTests
{
    [Fact]
    public void Ordinals_ShouldCompareNamesInPlace_BeforeLookingThemUp()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed class Item
            {
                [ValueSqlColumn("item_id")]
                public int Id { get; set; }

                public string Name { get; set; } = string.Empty;
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.ItemMapper.g.cs");

        generated.Should().Contain("if (reader.FieldCount >= 2");
        generated.Should().Contain("&& string.Equals(reader.GetName(0), \"item_id\", StringComparison.Ordinal)");
        generated.Should().Contain("&& string.Equals(reader.GetName(1), \"Name\", StringComparison.Ordinal)");
        generated.Should().Contain("Id = reader.GetOrdinal(\"item_id\");");
        generated.Should().Contain("Name = reader.GetOrdinal(\"Name\");");
        generated.Should().Contain("IsSequential = Id == 0 && Name == 1;");
    }

    [Fact]
    public void Ordinals_ShouldCompareNamesAtDeclaredPositions_WhenTheyCoverTheRow()
    {
        var generated = Generate(new("First", "int", "A", ordinal: 1, isNullable: false), new("Second", "int", "B", ordinal: 0, isNullable: false));

        generated.Should().Contain("string.Equals(reader.GetName(1), \"A\", StringComparison.Ordinal)");
        generated.Should().Contain("string.Equals(reader.GetName(0), \"B\", StringComparison.Ordinal)");
        generated.Should().Contain("First = 1;");
        generated.Should().Contain("Second = 0;");
    }

    [Theory]
    [InlineData("A", 0, "B", 5)]
    [InlineData("A", 1, "B", 1)]
    [InlineData("A", -1, "B", 0)]
    [InlineData("Same", 0, "Same", 1)]
    public void Ordinals_ShouldAlwaysLookNamesUp_WhenPositionsOrNamesAreAmbiguous(
        string firstName,
        int firstOrdinal,
        string secondName,
        int secondOrdinal)
    {
        var generated = Generate(
            new("First", "int", firstName, firstOrdinal, isNullable: false),
            new("Second", "int", secondName, secondOrdinal, isNullable: false));

        generated.Should().NotContain("reader.GetName(");
        generated.Should().Contain($"First = reader.GetOrdinal(\"{firstName}\");");
        generated.Should().Contain($"Second = reader.GetOrdinal(\"{secondName}\");");
    }

    private static string Generate(PropertyColumnInfo first, PropertyColumnInfo second)
        => new SqlServerMapperClassGenerator().Generate("Sample", "Item", [first, second]);
}
