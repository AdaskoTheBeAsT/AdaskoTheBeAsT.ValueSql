using System;
using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Reader extension helpers used by generated mappers.
/// Nullable helpers leverage <c>SqlDataReader.GetSql*</c> single-lookup getters where SQL types match
/// cleanly (avoiding redundant <c>IsDBNull</c> + <c>Get*</c> double column reads), and <see cref="GetBytesFast"/>
/// / <see cref="GetNullableBytes"/> return the array SqlClient read for the row instead of copying it.
/// <see cref="GetCharFast"/>/<see cref="GetNullableChar"/> work around <c>SqlDataReader.GetChar</c> throwing at runtime.
/// </summary>
public static class UnsafeReaderExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static T? GetNullableValue<T>(this SqlDataReader reader, int ordinal)
        where T : struct
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetFieldValue<T>(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static string? GetNullableString(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlString(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static bool? GetNullableBoolean(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlBoolean(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static byte? GetNullableByte(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlByte(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static short? GetNullableInt16(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlInt16(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static int? GetNullableInt32(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlInt32(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static long? GetNullableInt64(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlInt64(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static float? GetNullableSingle(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlSingle(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static double? GetNullableDouble(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlDouble(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static Guid? GetNullableGuid(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlGuid(ordinal);
        return value.IsNull ? null : value.Value;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static decimal? GetNullableDecimal(this SqlDataReader reader, int ordinal)
    {
        // Keep IsDBNull + GetDecimal instead of GetSqlDecimal so SQL MONEY/SMALLMONEY columns remain supported.
        return reader.IsDBNull(ordinal) ? null : reader.GetDecimal(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static DateTime? GetNullableDateTime(this SqlDataReader reader, int ordinal)
    {
        // Keep IsDBNull + GetDateTime instead of GetSqlDateTime so DATETIME2 full precision and range are preserved.
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static DateTimeOffset? GetNullableDateTimeOffset(this SqlDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTimeOffset(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static TimeSpan? GetNullableTimeSpan(this SqlDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal) ? null : reader.GetTimeSpan(ordinal);
    }

    /// <summary>
    /// Reads a binary column without the second copy that <c>GetFieldValue&lt;byte[]&gt;</c> and <c>SqlBinary.Value</c> make.
    /// Every row gets its own array. Without <c>SequentialAccess</c>, reading the same column of the same row
    /// again returns the same array, so copy it before changing it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static byte[] GetBytesFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetSqlBinary(ordinal).GetBackingArray();
    }

    /// <summary>
    /// Reads a nullable binary column like <see cref="GetBytesFast"/>, returning <see langword="null"/> for <c>DBNull</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static byte[]? GetNullableBytes(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlBinary(ordinal);
        return value.IsNull ? null : value.GetBackingArray();
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static int GetInt32Fast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetInt32(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static long GetInt64Fast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetInt64(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static decimal GetDecimalFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetDecimal(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static double GetDoubleFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetDouble(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static bool GetBooleanFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetBoolean(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static DateTime GetDateTimeFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetDateTime(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static Guid GetGuidFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetGuid(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static string GetStringFast(this SqlDataReader reader, int ordinal)
    {
        return reader.GetString(ordinal);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static bool IsDBNullFast(this SqlDataReader reader, int ordinal)
    {
        return reader.IsDBNull(ordinal);
    }

    /// <summary>
    /// Reads a single <see cref="char"/> value. <c>SqlDataReader.GetChar</c> is unsupported and
    /// throws, so the value is read as a string (typically <c>char(1)</c>/<c>nchar(1)</c>) and the
    /// first character is returned.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static char GetCharFast(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetString(ordinal);
        return value.Length > 0 ? value[0] : '\0';
    }

    /// <summary>
    /// Reads a nullable <see cref="char"/> value in a single lookup, returning <see langword="null"/> for <c>DBNull</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static char? GetNullableChar(this SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlString(ordinal);
        if (value.IsNull)
        {
            return null;
        }

        var text = value.Value;
        return text.Length > 0 ? text[0] : '\0';
    }
}
