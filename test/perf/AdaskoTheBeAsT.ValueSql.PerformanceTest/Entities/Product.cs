using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;

[ValueSqlMapper]
[ValueSqlTvp("dbo.ProductType", GenerationMode = TvpGenerationMode.Both)]
public sealed class Product
{
    public int Id { get; set; }

    [ValueSqlColumn(Length = 200)]
    public string Name { get; set; } = string.Empty;

    [ValueSqlColumn(Length = 1000)]
    public string? Description { get; set; }

    [ValueSqlColumn(Precision = 18, Scale = 2)]
    public decimal Price { get; set; }

    public int Quantity { get; set; }

    [ValueSqlColumn(Length = 100)]
    public string Category { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ModifiedAt { get; set; }

    public Guid ExternalId { get; set; }
}
