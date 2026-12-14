using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public static class NestedContainer
{
    [ValueSqlMapper]
    public sealed class InnerItem
    {
        public int Id { get; set; }

        public string Code { get; set; } = string.Empty;
    }
}
