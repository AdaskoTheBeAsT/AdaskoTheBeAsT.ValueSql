using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
[ValueSqlTvp("dbo.FlagItemType", GenerationMode = TvpGenerationMode.DbDataReader)]
public sealed class FlagItem
{
    public int Id { get; set; }

    public bool IsActive { get; set; }

    public bool? IsArchived { get; set; }
}
