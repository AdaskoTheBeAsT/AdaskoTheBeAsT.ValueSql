using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

internal sealed class TestAnalyzerConfigOptions(IReadOnlyDictionary<string, string> values)
    : AnalyzerConfigOptions
{
    private readonly IReadOnlyDictionary<string, string> _values = values;

    public override bool TryGetValue(string key, [NotNullWhen(returnValue: true)] out string? value)
        => _values.TryGetValue(key, out value);
}
