using System;
using System.Data.SqlTypes;
using System.Runtime.CompilerServices;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Reads the array held by a <see cref="SqlBinary"/> without the defensive copy made by <see cref="SqlBinary.Value"/>.
/// </summary>
internal static class SqlBinaryExtensions
{
    // The field is private to the BCL, so a rename in a future runtime must only cost the extra copy.
    private static readonly bool IsBackingArrayAccessible = ProbeBackingArray();

    /// <summary>
    /// Gets the array backing <paramref name="value"/>, or a copy when the runtime does not expose it.
    /// </summary>
    /// <exception cref="SqlNullValueException"><paramref name="value"/> is null.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#pragma warning disable S4200 // Native methods should be wrapped - the extern method is an UnsafeAccessor, not a native call
    public static byte[] GetBackingArray(this SqlBinary value)
#pragma warning restore S4200
    {
        return IsBackingArrayAccessible && BackingArray(ref value) is { } array
            ? array
            : value.Value;
    }

    private static bool ProbeBackingArray()
    {
        try
        {
            byte[] expected = [1];
            var probe = SqlBinary.WrapBytes(expected);
            return ReferenceEquals(BackingArray(ref probe), expected);
        }
        catch (MissingFieldException)
        {
            return false;
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_value")]
    private static extern ref byte[]? BackingArray(ref SqlBinary value);
}
