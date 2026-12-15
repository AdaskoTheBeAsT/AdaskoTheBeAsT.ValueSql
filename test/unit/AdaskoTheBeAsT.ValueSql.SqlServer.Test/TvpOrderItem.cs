using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlMapper]
[ValueSqlTvp("dbo.OrderItemType", GenerationMode = TvpGenerationMode.Both, GenerateValidator = true)]
[ValueSqlMerge("Orders", Schema = "dbo", MatchColumns = [nameof(Id)], OutputAction = true, OutputInserted = true)]
public sealed class TvpOrderItem
{
    public int Id { get; set; }

    [ValueSqlColumn(Length = 100)]
    public string Name { get; set; } = string.Empty;

    [ValueSqlColumn(Length = 200)]
    public string? Description { get; set; }

    [ValueSqlColumn(Precision = 18, Scale = 4)]
    public decimal Amount { get; set; }

    public DateTime CreatedAt { get; set; }

    public WideStatus Status { get; set; }

    public char Grade { get; set; }

    public sbyte Priority { get; set; }

    public byte[]? Payload { get; set; }

    public DateOnly OrderDate { get; set; }

    public TimeOnly OrderTime { get; set; }
}
