using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

[ValueSqlMapper]
public sealed class InheritedDerivedDto : InheritedBaseDto
{
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}
