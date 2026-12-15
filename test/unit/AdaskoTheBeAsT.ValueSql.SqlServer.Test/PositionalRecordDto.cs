using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlMapper]
public sealed record PositionalRecordDto(
    int Id,
    [ValueSqlColumn("DisplayName")] string Name,
    [ValueSqlColumn(Deduplicate = true)] string Category)
{
    public string? Notes { get; init; }

    [ValueSqlIgnore]
    public string? Computed { get; init; }
}
