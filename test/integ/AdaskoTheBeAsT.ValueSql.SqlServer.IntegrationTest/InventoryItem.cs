using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[ValueSqlMapper]
[ValueSqlTvp("dbo.InventoryItemType", GenerationMode = TvpGenerationMode.Both, GenerateValidator = true)]
[ValueSqlMerge("Inventory", Schema = "dbo", MatchColumns = [nameof(Id)], OutputAction = true, OutputInserted = true)]
public sealed class InventoryItem
{
    public int Id { get; set; }

    [ValueSqlColumn(Length = 100)]
    public string Sku { get; set; } = string.Empty;

    public int Quantity { get; set; }

    [ValueSqlColumn(Precision = 18, Scale = 4)]
    public decimal UnitPrice { get; set; }
}
