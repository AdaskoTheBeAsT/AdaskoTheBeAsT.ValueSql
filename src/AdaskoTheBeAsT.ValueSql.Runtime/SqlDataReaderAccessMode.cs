using System.Data;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Tells whether a <see cref="SqlDataReader"/> streams columns or buffers whole rows.
/// </summary>
internal static class SqlDataReaderAccessMode
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsSequential(SqlDataReader reader)
    {
        return IsCommandBehavior(reader, CommandBehavior.SequentialAccess);
    }

    // Documented "protected internal" member; SqlDataReader exposes its CommandBehavior in no other way.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = nameof(IsCommandBehavior))]
    private static extern bool IsCommandBehavior(SqlDataReader reader, CommandBehavior condition);
}
