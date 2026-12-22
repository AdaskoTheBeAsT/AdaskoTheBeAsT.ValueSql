using System;
using System.Linq;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class GeneratorCachingTests
{
    private const string Source = """
        using AdaskoTheBeAsT.ValueSql.Attributes;

        namespace Sample;

        [ValueSqlMapper]
        [ValueSqlTvp("dbo.ItemType")]
        [ValueSqlMerge("Items")]
        public sealed class Item
        {
            public int Id { get; set; }

            public string Name { get; set; } = string.Empty;
        }
        """;

    [Fact]
    public void Run_ShouldReuseModels_WhenEditDoesNotAffectAnnotatedTypes()
    {
        const string unrelatedEdit = """

            public static class Unrelated
            {
            }
            """;

        GetOutputReasons(Source + unrelatedEdit).Should().OnlyContain(static reason =>
            reason == IncrementalStepRunReason.Cached || reason == IncrementalStepRunReason.Unchanged);
    }

    [Fact]
    public void Run_ShouldRegenerate_WhenAnnotatedTypeChanges()
    {
        var edited = Source.Replace("public int Id", "public long Id", StringComparison.Ordinal);

        GetOutputReasons(edited).Should().Contain(IncrementalStepRunReason.Modified);
    }

    private static IncrementalStepRunReason[] GetOutputReasons(string editedSource)
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var compilation = GeneratorTestHost.CreateCompilation(Source, cancellationToken);
        var driver = GeneratorTestHost.CreateDriver().RunGenerators(compilation, cancellationToken);

        var edited = compilation.ReplaceSyntaxTree(
            compilation.SyntaxTrees[0],
            GeneratorTestHost.ParseText(editedSource, cancellationToken));
        var result = driver.RunGenerators(edited, cancellationToken).GetRunResult().Results.Single();

        result.GeneratedSources.Should().HaveCount(3);
        return
        [
            .. result.TrackedOutputSteps
                .SelectMany(static step => step.Value)
                .SelectMany(static step => step.Outputs)
                .Select(static output => output.Reason),
        ];
    }
}
