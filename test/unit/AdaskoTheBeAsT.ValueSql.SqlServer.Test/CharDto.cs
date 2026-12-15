using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlMapper]
public sealed class CharDto
{
    public int Id { get; set; }

    public char Grade { get; set; }

    public char? Flag { get; set; }
}
