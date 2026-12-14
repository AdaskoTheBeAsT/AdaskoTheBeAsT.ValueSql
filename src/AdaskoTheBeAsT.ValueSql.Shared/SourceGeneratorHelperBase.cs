using System.Text;
using AdaskoTheBeAsT.ValueSql.SourceGenerator.Abstractions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

public abstract class SourceGeneratorHelperBase
    : ISourceGeneratorHelper
{
    private readonly IMapperClassGenerator _mapperClassGenerator;

    protected SourceGeneratorHelperBase(
        IMapperClassGenerator mapperClassGenerator)
    {
        _mapperClassGenerator = mapperClassGenerator;
    }

    public void GenerateMapper(
        SourceProductionContext context,
        MapperTypeInfo mapperType)
    {
        var content = _mapperClassGenerator.Generate(mapperType);

        var hintName = mapperType.NamespaceName.Length == 0
            ? $"{mapperType.MapperName}.g.cs"
            : $"{mapperType.NamespaceName}.{mapperType.MapperName}.g.cs";

        context.AddSource(hintName, SourceText.From(content, Encoding.UTF8));
    }

    public abstract void GenerateAdditionalFiles(
        SourceProductionContext context,
        ValueSqlGeneratorOptions options);
}
