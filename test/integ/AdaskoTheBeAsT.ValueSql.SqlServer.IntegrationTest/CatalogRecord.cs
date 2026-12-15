using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
public sealed record CatalogRecord(
    int Id,
    string Name,
    [ValueSqlColumn(Deduplicate = true)] string Category,
    [ValueSqlColumn(Deduplicate = true)] string? Region);
