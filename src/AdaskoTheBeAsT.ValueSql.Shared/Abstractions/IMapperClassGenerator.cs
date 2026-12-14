using System.Collections.Generic;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator.Abstractions;

public interface IMapperClassGenerator
{
    string Generate(MapperTypeInfo mapperType);

    string Generate(
        string namespaceName,
        string className,
        IReadOnlyList<PropertyColumnInfo> properties);
}
