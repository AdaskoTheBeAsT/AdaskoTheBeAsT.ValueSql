using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

/// <summary>
/// Compiles source text and runs the ValueSql source generator over it inside the test process.
/// </summary>
internal static class GeneratorTestHost
{
    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);
    private static readonly ImmutableArray<MetadataReference> References = LoadReferences();

    public static GeneratorTestResult Run(
        string source,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? globalOptions = null)
    {
        var driver = CreateDriver(globalOptions).RunGeneratorsAndUpdateCompilation(
            CreateCompilation(source, cancellationToken),
            out var outputCompilation,
            out _,
            cancellationToken);

        return new GeneratorTestResult(outputCompilation, driver.GetRunResult().Results.Single());
    }

    public static CSharpCompilation CreateCompilation(string source, CancellationToken cancellationToken)
        => CSharpCompilation.Create(
            $"GeneratorTest_{Guid.NewGuid():N}",
            [ParseText(source, cancellationToken)],
            References,
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                allowUnsafe: true));

    public static SyntaxTree ParseText(string source, CancellationToken cancellationToken)
        => CSharpSyntaxTree.ParseText(source, ParseOptions, cancellationToken: cancellationToken);

    public static GeneratorDriver CreateDriver(IReadOnlyDictionary<string, string>? globalOptions = null)
        => CSharpGeneratorDriver.Create(
            [new SrcGen().AsSourceGenerator()],
            parseOptions: ParseOptions,
            optionsProvider: new TestAnalyzerConfigOptionsProvider(
                globalOptions ?? ImmutableDictionary<string, string>.Empty),
            driverOptions: new GeneratorDriverOptions(
                IncrementalGeneratorOutputKind.None,
                trackIncrementalGeneratorSteps: true));

    private static ImmutableArray<MetadataReference> LoadReferences()
    {
        var testAssemblyName = typeof(GeneratorTestHost).Assembly.GetName().Name;
        var trustedAssemblies = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!;

        return
        [
            .. trustedAssemblies
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => !string.Equals(
                    Path.GetFileNameWithoutExtension(path),
                    testAssemblyName,
                    StringComparison.OrdinalIgnoreCase))
                .Select(static path => MetadataReference.CreateFromFile(path)),
        ];
    }
}
