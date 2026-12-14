using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlTvp("dbo.StructItemType", GenerationMode = TvpGenerationMode.SqlDataRecord)]
public readonly record struct TvpStructItem(
    int Id,
    [ValueSqlColumn("ItemCode", Length = 50)] string Code,
    double Quantity);
