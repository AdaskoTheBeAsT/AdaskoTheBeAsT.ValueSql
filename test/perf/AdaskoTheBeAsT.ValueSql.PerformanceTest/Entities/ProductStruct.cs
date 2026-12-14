using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;

[ValueSqlMapper]
public readonly record struct ProductStruct(
    int Id,
    string Name,
    string? Description,
    decimal Price,
    int Quantity,
    [ValueSqlColumn(Deduplicate = true)] string Category,
    bool IsActive,
    DateTime CreatedAt,
    DateTime? ModifiedAt,
    Guid ExternalId);
