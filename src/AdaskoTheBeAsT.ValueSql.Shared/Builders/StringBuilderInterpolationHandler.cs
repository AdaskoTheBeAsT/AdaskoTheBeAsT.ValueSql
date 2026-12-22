using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator.Builders;

/// <summary>
/// Writes the parts of an interpolated string straight into a <see cref="StringBuilder"/>
/// using the invariant culture, without building an intermediate string.
/// </summary>
[InterpolatedStringHandler]
internal readonly ref struct StringBuilderInterpolationHandler
{
    private readonly StringBuilder _builder;

    public StringBuilderInterpolationHandler(int literalLength, int formattedCount, StringBuilder builder)
    {
        _ = literalLength;
        _ = formattedCount;
        _builder = builder;
    }

    public void AppendLiteral(string value) => _builder.Append(value);

    public void AppendFormatted(string? value) => _builder.Append(value);

    public void AppendFormatted<T>(T value)
        where T : IFormattable
        => _builder.Append(value.ToString(format: null, CultureInfo.InvariantCulture));
}
