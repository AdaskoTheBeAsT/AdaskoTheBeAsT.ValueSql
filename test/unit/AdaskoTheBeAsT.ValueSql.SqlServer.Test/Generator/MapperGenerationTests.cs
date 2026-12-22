using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class MapperGenerationTests
{
    private const string ProbeType = "Sample.Probe";
    private const string ProbeMethod = "Run";

    [Fact]
    public void Generate_ShouldCreateMapperAndRegistration_ForPublicClass()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed class Customer
            {
                public int Id { get; set; }

                public string Name { get; set; } = string.Empty;
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().Equal("Sample.CustomerMapper.g.cs");
        var generated = result.GetSource("Sample.CustomerMapper.g.cs");
        generated.Should().Contain("public readonly struct CustomerMapper");
        generated.Should().Contain("ValueSqlMapperRegistry<global::Sample.Customer>.Register(default(CustomerMapper));");
        generated.Should().Contain("Id = reader.GetInt32Fast(0)");
        generated.Should().Contain("Name = reader.GetStringFast(1)");
        generated.Should().Contain("IsSequential = Id == 0 && Name == 1;");
    }

    [Fact]
    public void Generate_ShouldUseConstructorAndInitializer_ForPositionalRecord()
    {
        const string source = """
            using System.Data;
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed record Invoice(int Id, [property: ValueSqlColumn("Invoice_Number")] string Number)
            {
                public decimal Total { get; init; }

                [ValueSqlIgnore]
                public string Comment { get; init; } = "untouched";
            }

            public static class Probe
            {
                public static object?[] Run()
                {
                    var table = new DataTable();
                    table.Columns.Add("Id", typeof(int));
                    table.Columns.Add("Invoice_Number", typeof(string));
                    table.Columns.Add("Total", typeof(decimal));
                    table.Rows.Add(7, "INV-7", 12.5m);
                    using var reader = table.CreateDataReader();
                    reader.Read();
                    var invoice = default(InvoiceMapper).Map(reader);
                    return [invoice.Id, invoice.Number, invoice.Total, invoice.Comment];
                }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken);

        result.Execute(ProbeType, ProbeMethod, TestContext.Current.CancellationToken)
            .Should().BeEquivalentTo(new object?[] { 7, "INV-7", 12.5m, "untouched" }, static o => o.WithStrictOrdering());
        var generated = result.GetSource("Sample.InvoiceMapper.g.cs");
        generated.Should().Contain("Number = reader.GetOrdinal(\"Invoice_Number\");");
        generated.Should().NotContain("Comment");
    }

    [Fact]
    public void Generate_ShouldFallBackToInitializer_WhenConstructorDoesNotMatchProperties()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed class Mixed
            {
                public Mixed()
                {
                }

                public Mixed(string id)
                {
                    Id = int.Parse(id);
                }

                public Mixed(int id, int unknown)
                {
                    Id = id + unknown;
                }

                private Mixed(int id)
                {
                    Id = id;
                }

                public static int Instances { get; set; }

                public int Id { get; set; }

                public int Computed => Id * 2;

                public int Hidden { get; private set; }

                internal int NotMapped { get; set; }

                public int this[int index] => index;
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.MixedMapper.g.cs");

        generated.Should().Contain("IsSequential = Id == 0;");
        generated.Should().NotContain("Computed");
        generated.Should().NotContain("Hidden");
        generated.Should().NotContain("NotMapped");
        generated.Should().NotContain("Instances");
    }

    [Fact]
    public void Generate_ShouldUseLongestMatchingConstructor_ForReadOnlyStruct()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public readonly struct Point
            {
                public Point(int x)
                    : this(x, 0)
                {
                }

                public Point(int x, int y)
                {
                    X = x;
                    Y = y;
                }

                public int X { get; }

                public int Y { get; }
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.PointMapper.g.cs");

        generated.Should().Contain("new global::Sample.Point(");
        generated.Should().Contain("IsSequential = X == 0 && Y == 1;");
    }

    [Fact]
    public void Generate_ShouldPlaceInheritedPropertiesFirst_AndUseHidingProperty()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            public class BaseItem
            {
                public int Id { get; set; }

                public string Code { get; set; } = string.Empty;
            }

            [ValueSqlMapper]
            public class DerivedItem : BaseItem
            {
                public string Label { get; set; } = string.Empty;

                public new long Id { get; set; }
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.DerivedItemMapper.g.cs");

        generated.Should().Contain("IsSequential = Id == 0 && Code == 1 && Label == 2;");
        generated.Should().Contain("Id = reader.GetInt64Fast(0)");
    }

    [Fact]
    public void Generate_ShouldPrefixContainingTypes_AndKeepInternalAccessibility_ForNestedType()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            public static class Outer
            {
                internal static class Middle
                {
                    [ValueSqlMapper]
                    public sealed class Inner
                    {
                        public int Id { get; set; }
                    }
                }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().Equal("Sample.Outer_Middle_InnerMapper.g.cs");
        result.GetSource("Sample.Outer_Middle_InnerMapper.g.cs")
            .Should().Contain("internal readonly struct Outer_Middle_InnerMapper : IValueSqlMapper<global::Sample.Outer.Middle.Inner>");
    }

    [Fact]
    public void Generate_ShouldOmitNamespace_ForGlobalNamespaceType()
    {
        const string source = """
            [AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMapper]
            public sealed class GlobalItem
            {
                public int Id { get; set; }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.HintNames.Should().Equal("GlobalItemMapper.g.cs");
        result.GetSource("GlobalItemMapper.g.cs").Should().NotContain("namespace ");
    }

    [Fact]
    public void Generate_ShouldCreateEmptyObject_WhenTypeHasNoMappableProperties()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed class Nothing;
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.NothingMapper.g.cs");

        generated.Should().Contain("IsSequential = true;");
        generated.Should().Contain("return new global::Sample.Nothing();");
        generated.Should().Contain("list.Add(new global::Sample.Nothing());");
    }

    [Fact]
    public void Generate_ShouldRouteDeduplicatedStringsThroughStringCache()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlMapper]
            public sealed class Product
            {
                [ValueSqlColumn(Name = "Category_Name", Deduplicate = true)]
                public string Category { get; set; } = string.Empty;

                [ValueSqlColumn(Deduplicate = true)]
                public string? Brand { get; set; }

                [ValueSqlColumn(Deduplicate = true)]
                public int Stock { get; set; }

                public string Name { get; set; } = string.Empty;
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.ProductMapper.g.cs");

        generated.Should().Contain("Category = stringCache.GetString(reader, 0)");
        generated.Should().Contain("Brand = stringCache.GetNullableString(reader, 1)");
        generated.Should().Contain("Stock = reader.GetInt32Fast(2)");
        generated.Should().Contain("Name = reader.GetStringFast(3)");
        generated.Should().Contain("MapWithOrdinals(SqlDataReader reader, in Ordinals ordinals, ValueSqlStringCache stringCache)");
        generated.Should().Contain("Category = reader.GetOrdinal(\"Category_Name\");");
    }

    [Theory]
    [InlineData(8, "[MethodImpl(MethodImplOptions.AggressiveInlining)]\r\n    public global::Sample.Sized Map(IDataReader reader)")]
    [InlineData(9, "[MethodImpl(MethodImplOptions.AggressiveOptimization)]\r\n    public global::Sample.Sized Map(IDataReader reader)")]
    public void Generate_ShouldInlinePerRowMethods_OnlyForNarrowTypes(int columnCount, string expected)
    {
        var properties = string.Join(
            '\n',
            Enumerable.Range(0, columnCount).Select(static i => string.Create(CultureInfo.InvariantCulture, $"public int P{i} {{ get; set; }}")));
        var source = $$"""
            namespace Sample;

            [AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMapper]
            public sealed class Sized
            {
                {{properties}}
            }
            """;

        GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.SizedMapper.g.cs")
            .ReplaceLineEndings("\r\n")
            .Should().Contain(expected);
    }

    [Theory]
    [InlineData("sales", "true")]
    [InlineData("", "not-a-boolean")]
    public void Generate_ShouldAcceptBuildProperties_WithoutChangingMapper(string schema, string useOrdinal)
    {
        const string source = """
            namespace Sample;

            [AdaskoTheBeAsT.ValueSql.Attributes.ValueSqlMapper]
            public sealed class Item
            {
                public int Id { get; set; }
            }
            """;
        var options = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["build_property.AdaskoTheBeAsT_ValueSql_DbSchema"] = schema,
            ["build_property.AdaskoTheBeAsT_ValueSql_UseOrdinal"] = useOrdinal,
        };

        var withOptions = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken, options)
            .ShouldCompile(TestContext.Current.CancellationToken);
        var withoutOptions = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken);

        withOptions.GetSource("Sample.ItemMapper.g.cs")
            .Should().Be(withoutOptions.GetSource("Sample.ItemMapper.g.cs"));
    }
}
