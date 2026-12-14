using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator.Abstractions;

public interface ISourceGeneratorHelper
{
    void GenerateMapper(
        SourceProductionContext context,
        MapperTypeInfo mapperType);

    void GenerateAdditionalFiles(
        SourceProductionContext context,
        ValueSqlGeneratorOptions options);
}
