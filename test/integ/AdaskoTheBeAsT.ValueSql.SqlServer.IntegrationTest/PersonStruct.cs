using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
public readonly record struct PersonStruct(
    int Id,
    string Name,
    string? Nickname,
    bool IsActive);
