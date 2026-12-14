using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
public sealed class NullableSample
{
    public int Id { get; set; }

    public bool? BoolVal { get; set; }

    public byte? ByteVal { get; set; }

    public short? ShortVal { get; set; }

    public int? IntVal { get; set; }

    public long? LongVal { get; set; }

    public float? FloatVal { get; set; }

    public double? DoubleVal { get; set; }

    public decimal? MoneyVal { get; set; }

    public decimal? DecimalVal { get; set; }

    public Guid? GuidVal { get; set; }

    public string? StringVal { get; set; }

    public char? CharVal { get; set; }

    public DateTime? DateTimeVal { get; set; }

    public DateTimeOffset? DateTimeOffsetVal { get; set; }

    public TimeSpan? TimeSpanVal { get; set; }

    public byte[]? BinaryVal { get; set; }
}
