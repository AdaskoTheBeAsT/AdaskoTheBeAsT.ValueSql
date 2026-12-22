using System;
using System.Collections.Generic;
using System.Globalization;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class TvpTypeMappingTests
{
    private const string ProbeType = "Sample.Probe";

    private const string ScalarSource = """
        using System;
        using System.Data;
        using System.Linq;
        using AdaskoTheBeAsT.ValueSql.Attributes;

        namespace Sample;

        [ValueSqlTvp("dbo.EverythingType", GenerationMode = TvpGenerationMode.Both)]
        public sealed class Everything
        {
            public bool Bool { get; set; } = true;
            public byte Byte { get; set; } = 1;
            public sbyte SByte { get; set; } = -2;
            public short Short { get; set; } = 3;
            public ushort UShort { get; set; } = 4;
            public int Int { get; set; } = 5;
            public uint UInt { get; set; } = 6;
            public long Long { get; set; } = 7;
            [ValueSqlColumn(Precision = 20, Scale = 0)]
            public ulong ULong { get; set; } = 8;
            public float Float { get; set; } = 9.5f;
            public double Double { get; set; } = 10.5;
            [ValueSqlColumn(Precision = 10, Scale = 2)]
            public decimal Decimal { get; set; } = 11.25m;
            public char Char { get; set; } = 'C';
            public string String { get; set; } = "text";
            [ValueSqlColumn(DateTimePrecision = 3)]
            public DateTime DateTime { get; set; } = new(2026, 1, 2);
            public DateTimeOffset DateTimeOffset { get; set; } = new(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1));
            public Guid Guid { get; set; } = new("11111111-2222-3333-4444-555555555555");
            public TimeSpan TimeSpan { get; set; } = new(1, 2, 3);
            public DateOnly DateOnly { get; set; } = new(2026, 5, 6);
            public TimeOnly TimeOnly { get; set; } = new(7, 8, 9);
            public byte[] Bytes { get; set; } = [1, 2];
            public object Object { get; set; } = "boxed";
        }

        [ValueSqlTvp("dbo.NullableType", GenerationMode = TvpGenerationMode.Both)]
        public sealed class NullableEverything
        {
            public bool? Bool { get; set; }
            public byte? Byte { get; set; }
            public sbyte? SByte { get; set; }
            public short? Short { get; set; }
            public ushort? UShort { get; set; }
            public int? Int { get; set; }
            public uint? UInt { get; set; }
            public long? Long { get; set; }
            [ValueSqlColumn(Precision = 20, Scale = 0)]
            public ulong? ULong { get; set; }
            public float? Float { get; set; }
            public double? Double { get; set; }
            public decimal? Decimal { get; set; }
            public char? Char { get; set; }
            public string? String { get; set; }
            public DateTime? DateTime { get; set; }
            public DateTimeOffset? DateTimeOffset { get; set; }
            public Guid? Guid { get; set; }
            public TimeSpan? TimeSpan { get; set; }
            public DateOnly? DateOnly { get; set; }
            public TimeOnly? TimeOnly { get; set; }
            public byte[]? Bytes { get; set; }
            public object? Object { get; set; }
        }

        public static class Probe
        {
            public static object[] FillRecord()
            {
                var record = default(EverythingTvpMapper).ToSqlDataRecords(new[] { new Everything() }).Single();
                var values = new object[record.FieldCount];
                record.GetValues(values);
                return values;
            }

            public static object[] FillNullRecord()
            {
                var record = default(NullableEverythingTvpMapper).ToSqlDataRecords(new[] { new NullableEverything() }).Single();
                var values = new object[record.FieldCount];
                record.GetValues(values);
                return values;
            }

            public static object[] ReadWithTypedGetters()
            {
                using var reader = default(EverythingTvpMapper).ToDataReader([new Everything()]);
                reader.Read();
                return
                [
                    reader.GetBoolean(0), reader.GetByte(1), reader.GetInt16(2), reader.GetInt16(3), reader.GetInt32(4),
                    reader.GetInt32(5), reader.GetInt64(6), reader.GetInt64(7), reader.GetDecimal(8), reader.GetFloat(9),
                    reader.GetDouble(10), reader.GetDecimal(11), reader.GetString(12), reader.GetString(13),
                    reader.GetDateTime(14), reader.GetValue(15), reader.GetGuid(16), reader.GetValue(17),
                    reader.GetDateTime(18), reader.GetValue(19), reader.GetValue(20), reader.GetValue(21),
                ];
            }

            public static object[] ReadNulls()
            {
                using var reader = default(NullableEverythingTvpMapper).ToDataReader([new NullableEverything()]);
                reader.Read();
                return Enumerable.Range(0, reader.FieldCount).Select(reader.GetValue).ToArray();
            }
        }
        """;

    private static readonly object[] ExpectedSqlValues =
    [
        true, (byte)1, (short)-2, (short)3, 4, 5, 6L, 7L, 8m, 9.5f, 10.5d, 11.25m, "C", "text",
        new DateTime(2026, 1, 2, 0, 0, 0, DateTimeKind.Unspecified),
        new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.FromHours(1)),
        new Guid(0x11111111, 0x2222, 0x3333, 0x44, 0x44, 0x55, 0x55, 0x55, 0x55, 0x55, 0x55),
        new TimeSpan(1, 2, 3),
        new DateTime(2026, 5, 6, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(7, 8, 9), new byte[] { 1, 2 }, "boxed",
    ];

    [Theory]
    [InlineData("FillRecord")]
    [InlineData("ReadWithTypedGetters")]
    public void GeneratedCode_ShouldConvertEveryScalarType_ToItsSqlValue(string probeMethod)
    {
        var actual = GeneratorTestHost.Run(ScalarSource, TestContext.Current.CancellationToken)
            .Execute(ProbeType, probeMethod, TestContext.Current.CancellationToken);

        actual.Should().BeEquivalentTo(ExpectedSqlValues, static o => o.WithStrictOrdering());
    }

    [Theory]
    [InlineData("FillNullRecord")]
    [InlineData("ReadNulls")]
    public void GeneratedCode_ShouldWriteDbNull_ForEveryNullableScalarType(string probeMethod)
    {
        var actual = GeneratorTestHost.Run(ScalarSource, TestContext.Current.CancellationToken)
            .Execute(ProbeType, probeMethod, TestContext.Current.CancellationToken);

        var values = actual.Should().BeOfType<object[]>().Subject;
        values.Should().HaveCount(ExpectedSqlValues.Length);
        values.Should().OnlyContain(static value => value is DBNull);
    }

    [Theory]
    [InlineData("byte", "TinyInt", "SetByte", "byte")]
    [InlineData("sbyte", "SmallInt", "SetInt16", "short")]
    [InlineData("short", "SmallInt", "SetInt16", "short")]
    [InlineData("ushort", "Int", "SetInt32", "int")]
    [InlineData("int", "Int", "SetInt32", "int")]
    [InlineData("uint", "BigInt", "SetInt64", "long")]
    [InlineData("long", "BigInt", "SetInt64", "long")]
    [InlineData("ulong", "Decimal", "SetDecimal", "decimal")]
    public void Generate_ShouldStoreEnum_AsItsUnderlyingSqlType(
        string underlyingType,
        string sqlDbType,
        string setter,
        string clrType)
    {
        var source = $$"""
            using AdaskoTheBeAsT.ValueSql.Attributes;

            namespace Sample;

            public enum Kind : {{underlyingType}}
            {
                None = 0,
            }

            [ValueSqlTvp("dbo.ItemType", GenerationMode = TvpGenerationMode.Both)]
            public sealed class Item
            {
                public Kind Required { get; set; }

                public Kind? Optional { get; set; }
            }
            """;

        var generated = GeneratorTestHost.Run(source, TestContext.Current.CancellationToken)
            .ShouldCompile(TestContext.Current.CancellationToken)
            .GetSource("Sample.ItemTvpMapper.g.cs");

        generated.Should().Contain($"new SqlMetaData(\"Required\", SqlDbType.{sqlDbType}");
        generated.Should().Contain($"record.{setter}(0, ({clrType})item.Required);");
        generated.Should().Contain($"record.{setter}(1, ({clrType})item.Optional.Value); else record.SetDBNull(1);");
        generated.Should().Contain($"1 => item.Optional.HasValue ? (object)({clrType})item.Optional.Value : DBNull.Value,");
    }

    [Theory]
    [InlineData("date", "SqlDbType.Date)")]
    [InlineData("datetime", "SqlDbType.DateTime)")]
    [InlineData("datetime2", "SqlDbType.DateTime2, 0, 7)")]
    [InlineData("smalldatetime", "SqlDbType.SmallDateTime)")]
    [InlineData("datetimeoffset", "SqlDbType.DateTimeOffset, 0, 7)")]
    [InlineData("time", "SqlDbType.Time, 0, 7)")]
    [InlineData("varchar", "SqlDbType.VarChar, 4000)")]
    [InlineData("nvarchar", "SqlDbType.NVarChar, 4000)")]
    [InlineData("char", "SqlDbType.Char, 4000)")]
    [InlineData("nchar", "SqlDbType.NChar, 4000)")]
    [InlineData("text", "SqlDbType.Text)")]
    [InlineData("ntext", "SqlDbType.NText)")]
    [InlineData("binary", "SqlDbType.Binary, -1)")]
    [InlineData("varbinary", "SqlDbType.VarBinary, -1)")]
    [InlineData("image", "SqlDbType.Image)")]
    [InlineData("money", "SqlDbType.Money)")]
    [InlineData("smallmoney", "SqlDbType.SmallMoney)")]
    [InlineData("xml", "SqlDbType.Xml)")]
    [InlineData("geography", "SqlDbType.NVarChar, 4000)")]
    public void Generate_ShouldHonorExplicitSqlType(string sqlType, string expected)
    {
        var property = new PropertyColumnInfo(
            "Value",
            "string",
            "Value",
            ordinal: null,
            isNullable: false,
            sqlType: sqlType);

        Generate([property]).Should().Contain($"new SqlMetaData(\"Value\", {expected}");
    }

    [Theory]
    [InlineData("string", -1, "NVarChar, -1)", -1)]
    [InlineData("string", 25, "NVarChar, 25)", 25)]
    [InlineData("System.String", -2, "NVarChar, 4000)", 4000)]
    [InlineData("byte[]", 16, "VarBinary, 16)", 16)]
    [InlineData("System.Byte[]", -2, "VarBinary, -1)", -1)]
    [InlineData("char", -2, "NChar, 1)", 1)]
    public void Generate_ShouldUseColumnLength_InMetaDataAndSchemaTable(
        string typeName,
        int length,
        string expectedMetaData,
        int expectedColumnSize)
    {
        var property = new PropertyColumnInfo("Value", typeName, "Value", ordinal: null, isNullable: false, length);

        var generated = Generate([property]);

        generated.Should().Contain($"new SqlMetaData(\"Value\", SqlDbType.{expectedMetaData}");
        generated.Should()
            .Contain(string.Create(CultureInfo.InvariantCulture, $"table.Rows.Add(\"Value\", 0, {expectedColumnSize}, "));
    }

    [Theory]
    [InlineData("System.Nullable<System.Int32>")]
    [InlineData("global::System.Nullable<int>")]
    [InlineData("int?")]
    public void Generate_ShouldUnwrapNullableTypeNames(string typeName)
    {
        IList<PropertyColumnInfo> properties =
        [
            new("Value", typeName, "Value", ordinal: null, isNullable: true),
        ];

        Generate(properties)
            .Should().Contain("if (item.Value.HasValue) record.SetInt32(0, item.Value.Value); else record.SetDBNull(0);");
    }

    [Fact]
    public void Generate_ShouldTreatEnumWithUnknownUnderlyingType_AsInt()
    {
        var property = new PropertyColumnInfo(
            "Value",
            "Sample.Kind",
            "Value",
            ordinal: null,
            isNullable: false,
            isEnum: true);

        Generate([property]).Should().Contain("record.SetInt32(0, (int)item.Value);");
    }

    private static string Generate(IList<PropertyColumnInfo> properties)
        => SqlServerTvpMapperClassGenerator.Generate(
            "Sample",
            "Item",
            "ItemType",
            "dbo",
            generationMode: 2,
            properties);
}
