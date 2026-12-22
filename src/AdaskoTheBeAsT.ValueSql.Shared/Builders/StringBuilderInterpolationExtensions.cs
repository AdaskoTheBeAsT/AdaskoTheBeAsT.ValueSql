using System.Runtime.CompilerServices;
using System.Text;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator.Builders;

internal static class StringBuilderInterpolationExtensions
{
    public static StringBuilder AppendInterpolated(
        this StringBuilder builder,
        [InterpolatedStringHandlerArgument(nameof(builder))] StringBuilderInterpolationHandler handler)
    {
        // The handler has already written its content to the builder.
        _ = handler;
        return builder;
    }

    public static StringBuilder AppendInterpolatedLine(
        this StringBuilder builder,
        [InterpolatedStringHandlerArgument(nameof(builder))] StringBuilderInterpolationHandler handler)
    {
        return builder.AppendInterpolated(handler).AppendLine();
    }
}
