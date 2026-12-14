using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlMapper]
public readonly record struct ReadOnlyStructDto(
    int Id,
    long Timestamp,
    double Value,
    string? Tag);
