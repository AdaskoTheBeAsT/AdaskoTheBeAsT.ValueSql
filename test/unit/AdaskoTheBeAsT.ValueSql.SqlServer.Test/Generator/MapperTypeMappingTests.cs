using System;
using System.Globalization;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class MapperTypeMappingTests
{
    private const string ProbeType = "Sample.Probe";

    private const string ScalarSource = """
        using System;
        using System.Data;
        using System.Linq;
        using AdaskoTheBeAsT.ValueSql.Attributes;

        namespace Sample;

        [ValueSqlMapper]
        public sealed class Everything
        {
            public bool Bool { get; set; }
            public byte Byte { get; set; }
            public short Short { get; set; }
            public int Int { get; set; }
            public long Long { get; set; }
            public float Float { get; set; }
            public double Double { get; set; }
            public decimal Decimal { get; set; }
            public string String { get; set; } = string.Empty;
            public DateTime DateTime { get; set; }
            public Guid Guid { get; set; }
            public DateTimeOffset DateTimeOffset { get; set; }
            public TimeSpan TimeSpan { get; set; }
            public DateOnly DateOnly { get; set; }
            public TimeOnly TimeOnly { get; set; }
            public char Char { get; set; }
            public byte[] Bytes { get; set; } = [];
            public object Object { get; set; } = new();
            public uint UInt { get; set; }
            public bool? NullableBool { get; set; }
            public byte? NullableByte { get; set; }
            public short? NullableShort { get; set; }
            public int? NullableInt { get; set; }
            public long? NullableLong { get; set; }
            public float? NullableFloat { get; set; }
            public double? NullableDouble { get; set; }
            public decimal? NullableDecimal { get; set; }
            public string? NullableString { get; set; }
            public DateTime? NullableDateTime { get; set; }
            public Guid? NullableGuid { get; set; }
            public DateTimeOffset? NullableDateTimeOffset { get; set; }
            public TimeSpan? NullableTimeSpan { get; set; }
            public DateOnly? NullableDateOnly { get; set; }
            public TimeOnly? NullableTimeOnly { get; set; }
            public char? NullableChar { get; set; }
            public byte[]? NullableBytes { get; set; }
            public object? NullableObject { get; set; }
            public uint? NullableUInt { get; set; }
        }

        public static class Probe
        {
            private static readonly object[] Values =
            [
                true, (byte)1, (short)2, 3, 4L, 5.5f, 6.5d, 7.5m, "text", new DateTime(2026, 1, 2),
                new Guid("11111111-2222-3333-4444-555555555555"), new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)),
                new TimeSpan(1, 2, 3), new DateTime(2026, 5, 6), new TimeSpan(7, 8, 9), "Z", new byte[] { 1, 2 }, "boxed", 8u,
            ];

            public static object?[] MapValues() => Map([.. Values, .. Values]);

            public static object?[] MapNulls() => Map([.. Values, .. Enumerable.Repeat<object>(DBNull.Value, Values.Length)]);

            private static object?[] Map(object[] row)
            {
                var table = new DataTable();
                for (var i = 0; i < row.Length; i++)
                {
                    table.Columns.Add("C" + i, Values[i % Values.Length].GetType());
                }

                table.Rows.Add(row);
                using var reader = table.CreateDataReader();
                reader.Read();
                var item = default(EverythingMapper).Map(reader);
                return typeof(Everything).GetProperties().Select(p => p.GetValue(item)).ToArray();
            }
        }
        """;

    private static readonly object?[] ExpectedValues =
    [
        true, (byte)1, (short)2, 3, 4L, 5.5f, 6.5d, 7.5m, "text", new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Unspecified),
        new Guid(0x11111111, 0x2222, 0x3333, 0x44, 0x44, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55),
        new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)),
        new TimeSpan(1, 2, 3), new DateOnly(2026, 5, 6), new TimeOnly(7, 8, 9), 'Z', new byte[] { 1, 2 }, "boxed", 8u,
    ];

    [Fact]
    public void Map_ShouldReadEveryScalarType_WhenValuesArePresent()
    {
        var actual = GeneratorTestHost.Run(ScalarSource, TestContext.Current.CancellationToken)
            .Execute(ProbeType, "MapValues", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(
            (object?[])[.. ExpectedValues, .. ExpectedValues],
            static o => o.WithStrictOrdering());
    }

    [Fact]
    public void Map_ShouldReturnNull_ForEveryNullableScalarType_WhenColumnIsDbNull()
    {
        var actual = GeneratorTestHost.Run(ScalarSource, TestContext.Current.CancellationToken)
            .Execute(ProbeType, "MapNulls", TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(
            (object?[])[.. ExpectedValues, .. new object?[ExpectedValues.Length]],
            static o => o.WithStrictOrdering());
    }

    [Theory]
    [InlineData("byte", "GetByte", "GetNullableByte")]
    [InlineData("short", "GetInt16", "GetNullableInt16")]
    [InlineData("int", "GetInt32", "GetNullableInt32")]
    [InlineData("long", "GetInt64", "GetNullableInt64")]
    [InlineData("sbyte", "GetByte", null)]
    [InlineData("ushort", "GetInt16", null)]
    [InlineData("uint", "GetInt32", null)]
    [InlineData("ulong", "GetInt64", null)]
    public void Generate_ShouldPickReaderMethod_ForEnumUnderlyingType(
        string underlyingType,
        string readerMethod,
        string? nullableReaderMethod)
    {
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            public enum Kind : {{underlyingType}}
            {
                None = 0,
            }

            [ValueSqlMapper]
            public sealed class Item
            {
                public Kind Required { get; set; }

                public Kind? Optional { get; set; }
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.ItemMapper.g.cs");

        var expectedNullable = nullableReaderMethod is null
            ? $"Optional = reader.IsDBNull(1) ? null : (global::Sample.Kind?)reader.{readerMethod}(1)"
            : $"Optional = (global::Sample.Kind?)reader.{nullableReaderMethod}(1)";
        generated.Should().Contain($"Required = (global::Sample.Kind)reader.{readerMethod}(0)");
        generated.Should().Contain(expectedNullable);
    }

    [Theory]
    [InlineData("System.Int32", "reader.GetInt32(0)")]
    [InlineData("global::System.Guid", "reader.GetGuid(0)")]
    [InlineData("System.String", "reader.GetString(0)")]
    [InlineData("System.Char", "reader.GetString(0)[0]")]
    [InlineData("System.Byte[]", "(byte[])reader.GetValue(0)")]
    [InlineData("Sample.Money", "(Sample.Money)reader.GetValue(0)")]
    public void Generate_ShouldRecognizeFrameworkTypeNames_WhenModelIsBuiltByHand(string typeName, string expected)
    {
        var generated = GenerateSingleProperty(typeName, isNullable: false);

        generated.Should().Contain($"Value = {expected}");
    }

    [Theory]
    [InlineData("System.Nullable<System.Int64>", "(long?)reader.GetInt64(0)")]
    [InlineData("global::System.Nullable<int>", "(int?)reader.GetInt32(0)")]
    [InlineData("Sample.Money?", "(Sample.Money?)reader.GetValue(0)")]
    public void Generate_ShouldUnwrapNullableTypeNames_WhenModelIsBuiltByHand(string typeName, string expected)
    {
        var generated = GenerateSingleProperty(typeName, isNullable: true);

        generated.Should().Contain($"Value = reader.IsDBNull(0) ? null : {expected}");
    }

    [Fact]
    public void Generate_ShouldUseIntReader_WhenEnumUnderlyingTypeIsUnknown()
    {
        var property = new PropertyColumnInfo(
            "Value",
            "Sample.Kind?",
            "Value",
            ordinal: null,
            isNullable: true,
            isEnum: true);

        var generated = new SqlServerMapperClassGenerator().Generate("Sample", "Item", [property]);

        generated.Should().Contain("Value = reader.IsDBNull(0) ? null : (Sample.Kind?)reader.GetInt32(0)");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(12)]
    public void Generate_ShouldUseExplicitOrdinal_WhenProvided(int ordinal)
    {
        var property = new PropertyColumnInfo("Value", "int", "Value", ordinal, isNullable: false);

        var generated = new SqlServerMapperClassGenerator().Generate("Sample", "Item", [property]);

        var expected = ordinal.ToString(CultureInfo.InvariantCulture);
        generated.Should().Contain($"Value = reader.GetInt32Fast({expected})");
        generated.Should().Contain($"IsSequential = Value == {expected};");
    }

    private static string GenerateSingleProperty(string typeName, bool isNullable)
        => new SqlServerMapperClassGenerator().Generate(
            "Sample",
            "Item",
            [new PropertyColumnInfo("Value", typeName, "Value", ordinal: null, isNullable)]);
}
