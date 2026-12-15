using System.Linq;
using System.Text;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace AdaskoTheBeAsT.ValueSql.SqlServer;

public sealed class SqlServerSourceGenerationHelper
    : SourceGeneratorHelperBase
{
    public SqlServerSourceGenerationHelper()
        : base(new SqlServerMapperClassGenerator())
    {
    }

    public static void GenerateTvp(
        SourceProductionContext context,
        TvpTypeInfo tvpType)
    {
        var content = SqlServerTvpMapperClassGenerator.Generate(tvpType);
        var hintName = tvpType.NamespaceName.Length == 0
            ? $"{tvpType.MapperName}.g.cs"
            : $"{tvpType.NamespaceName}.{tvpType.MapperName}.g.cs";

        context.AddSource(hintName, SourceText.From(content, Encoding.UTF8));

        if (tvpType.GenerateValidator)
        {
            var validatorContent = SqlServerTvpScriptGenerator.GenerateValidationClass(
                tvpType.NamespaceName,
                tvpType.PrefixName,
                tvpType.Schema ?? "dbo",
                tvpType.SqlTypeName,
                tvpType.Properties.ToList());

            var validatorHintName = tvpType.NamespaceName.Length == 0
                ? $"{tvpType.ValidatorName}.g.cs"
                : $"{tvpType.NamespaceName}.{tvpType.ValidatorName}.g.cs";

            context.AddSource(validatorHintName, SourceText.From(validatorContent, Encoding.UTF8));
        }
    }

    public static void GenerateMerge(
        SourceProductionContext context,
        MergeTypeInfo mergeType)
    {
        var content = SqlServerMergeGenerator.Generate(mergeType);
        var hintName = mergeType.NamespaceName.Length == 0
            ? $"{mergeType.ExtensionClassName}.g.cs"
            : $"{mergeType.NamespaceName}.{mergeType.ExtensionClassName}.g.cs";

        context.AddSource(hintName, SourceText.From(content, Encoding.UTF8));
    }

    public override void GenerateAdditionalFiles(
        SourceProductionContext context,
        ValueSqlGeneratorOptions options)
    {
    }
}
