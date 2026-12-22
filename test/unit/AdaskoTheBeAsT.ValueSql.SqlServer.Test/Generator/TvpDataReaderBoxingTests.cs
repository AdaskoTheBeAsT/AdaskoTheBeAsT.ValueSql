using System;
using System.Linq;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class TvpDataReaderBoxingTests
{
    private const string BooleanBoxField = "private static readonly object BoxedTrue = true;";
    private const string MapperHintName = "Sample.ItemTvpMapper.g.cs";
    private const string ProbeType = "Sample.Probe";

    [Fact]
    public void GetValue_ShouldReuseBoxedBooleans_ForRequiredAndNullableColumns()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp("dbo.ItemType", GenerationMode = TvpGenerationMode.DbDataReader)]
            public sealed class Item
            {
                public bool Required { get; set; }

                public bool? Optional { get; set; }
            }

            public static class Probe
            {
                public static object[] Run()
                {
                    using var reader = default(ItemTvpMapper).ToDataReader(
                    [
                        new Item { Required = true, Optional = true },
                        new Item { Required = false, Optional = false },
                        new Item { Required = true, Optional = null },
                    ]);
                    var values = new object[6];
                    for (var row = 0; row < 3; row++)
                    {
                        reader.Read();
                        values[row * 2] = reader.GetValue(0);
                        values[(row * 2) + 1] = reader.GetValue(1);
                    }

                    return values;
                }
            }
            """;

        var result = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken);

        result.GetSource(MapperHintName).Should().Contain(BooleanBoxField);
        var values = result.Execute(ProbeType, "Run", TestContext.Current.CancellationToken)
            .Should().BeOfType<object[]>().Subject;
        values.Should().Equal(true, true, false, false, true, DBNull.Value);
        values[1].Should().BeSameAs(values[0]);
        values[3].Should().BeSameAs(values[2]);
        values[4].Should().BeSameAs(values[0]);
    }

    [Fact]
    public void Generate_ShouldNotEmitBooleanBoxes_WithoutBooleanColumns()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp("dbo.ItemType", GenerationMode = TvpGenerationMode.DbDataReader)]
            public sealed class Item
            {
                public int Id { get; set; }

                public string Name { get; set; } = string.Empty;
            }
            """;

        GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource(MapperHintName)
            .Should().NotContain("BoxedTrue");
    }

    [Fact]
    public void GetValue_ShouldKeepEachColumnType_WhenAllColumnsAreNumeric()
    {
        const string source = """
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            [ValueSqlTvp("dbo.ItemType", GenerationMode = TvpGenerationMode.DbDataReader)]
            public sealed class Item
            {
                public short Small { get; set; } = 1;

                public int Medium { get; set; } = 2;

                public long Large { get; set; } = 3;
            }

            public static class Probe
            {
                public static object[] Run()
                {
                    using var reader = default(ItemTvpMapper).ToDataReader([new Item()]);
                    reader.Read();
                    return [reader.GetValue(0), reader.GetValue(1), reader.GetValue(2)];
                }
            }
            """;

        var values = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .Execute(ProbeType, "Run", TestContext.Current.CancellationToken)
            .Should().BeOfType<object[]>().Subject;

        // Equal() treats 1 and 1L as the same number, so the types are compared separately.
        values.Should().Equal((short)1, 2, 3L);
        values.Select(static value => value.GetType()).Should().Equal(typeof(short), typeof(int), typeof(long));
    }
}
