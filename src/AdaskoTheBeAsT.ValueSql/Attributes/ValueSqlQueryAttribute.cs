using System;

namespace AdaskoTheBeAsT.ValueSql.Attributes;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class ValueSqlQueryAttribute(string sql) : Attribute
{
    public string Sql { get; } = sql;
}
