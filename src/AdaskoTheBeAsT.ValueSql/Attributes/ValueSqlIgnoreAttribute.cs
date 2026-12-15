using System;

namespace AdaskoTheBeAsT.ValueSql.Attributes;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Parameter, Inherited = false)]
public sealed class ValueSqlIgnoreAttribute : Attribute
{
}
