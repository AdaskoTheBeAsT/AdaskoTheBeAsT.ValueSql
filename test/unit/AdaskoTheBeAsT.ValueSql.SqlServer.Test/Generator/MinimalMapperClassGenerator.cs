using System.Text;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

/// <summary>
/// Overrides only the abstract members, so the default output of <see cref="MapperClassGeneratorBase"/> stays visible.
/// </summary>
internal sealed class MinimalMapperClassGenerator : MapperClassGeneratorBase
{
    protected override void GenerateMapMethod(StringBuilder sb, MapperTypeInfo mapperType)
    {
        foreach (var property in mapperType.Properties)
        {
            sb.Append("    // ").AppendLine(GetReaderMethod(property.PropertyType, property.IsNullable));
        }
    }

    protected override string GetReaderMethod(string propertyType, bool isNullable)
        => isNullable ? $"{propertyType} NULL" : $"{propertyType} NOT NULL";
}
