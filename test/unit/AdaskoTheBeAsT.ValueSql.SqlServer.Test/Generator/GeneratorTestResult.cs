using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using AwesomeAssertions;
using Microsoft.CodeAnalysis;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

internal sealed class GeneratorTestResult(Compilation outputCompilation, GeneratorRunResult runResult)
{
    private readonly Compilation _outputCompilation = outputCompilation;
    private readonly GeneratorRunResult _runResult = runResult;

    public IReadOnlyList<string> HintNames { get; } = [.. runResult.GeneratedSources.Select(static s => s.HintName)];

    public string GetSource(string hintName)
    {
        HintNames.Should().Contain(hintName);
        return _runResult.GeneratedSources
            .Single(s => string.Equals(s.HintName, hintName, StringComparison.Ordinal))
            .SourceText
            .ToString();
    }

    public GeneratorTestResult ShouldCompile(CancellationToken cancellationToken)
    {
        _runResult.Exception.Should().BeNull();
        _outputCompilation.GetDiagnostics(cancellationToken)
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .BeEmpty();
        return this;
    }

    /// <summary>
    /// Emits the compilation with the generated code and invokes a parameterless static method from it.
    /// </summary>
    /// <param name="typeName">The full name of the type declared in the test source.</param>
    /// <param name="methodName">The public static method to invoke.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value returned by the method.</returns>
    public object? Execute(string typeName, string methodName, CancellationToken cancellationToken)
    {
        using var stream = new MemoryStream();
        var emitResult = _outputCompilation.Emit(stream, cancellationToken: cancellationToken);
        emitResult.Diagnostics
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Should()
            .BeEmpty();

        var type = Assembly.Load(stream.ToArray()).GetType(typeName, throwOnError: true)!;
        return type.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static)!.Invoke(obj: null, parameters: null);
    }
}
