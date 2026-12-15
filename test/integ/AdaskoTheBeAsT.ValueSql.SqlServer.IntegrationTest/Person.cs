using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
public sealed class Person
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Nickname { get; set; }

    public char Grade { get; set; }

    public char? Flag { get; set; }

    public decimal Score { get; set; }

    public double Ratio { get; set; }

    public long Ticks { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public Guid ExternalId { get; set; }
}
