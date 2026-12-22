using System;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.IO;

namespace AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

/// <summary>
/// Extension methods for reading binary columns from <see cref="SqlDataReader"/> with few allocations.
/// With <c>CommandBehavior.SequentialAccess</c> the bytes go from the network buffer straight into pooled memory.
/// Otherwise SqlClient has already allocated an array for the value, and these methods read that array without copying it again.
/// </summary>
public static class BinaryReaderExtensions
{
    /// <summary>
    /// Reads a binary column directly into a <see cref="RecyclableMemoryStream"/> via <see cref="IBufferWriter{T}"/>,
    /// avoiding LOH allocations and intermediate buffer copies.
    /// Returns an empty stream if the column is <c>DBNull</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RecyclableMemoryStream GetBinaryAsStream(
        this SqlDataReader reader,
        int ordinal)
    {
        return GetBinaryAsStreamOrNull(reader, ordinal) ?? BinaryBufferPool.GetStream(0);
    }

    /// <summary>
    /// Reads a binary column directly into a <see cref="RecyclableMemoryStream"/> via <see cref="IBufferWriter{T}"/>,
    /// returning <see langword="null"/> without renting a stream when the column is <c>DBNull</c>.
    /// </summary>
    public static RecyclableMemoryStream? GetBinaryAsStreamOrNull(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        if (TryGetBufferedArray(reader, ordinal, out var buffered))
        {
            return BinaryBufferPool.GetStream(buffered.AsSpan());
        }

        var stream = BinaryBufferPool.GetStream();
        try
        {
            using var source = reader.GetStream(ordinal);
            while (true)
            {
                // Without a size hint the stream returns the rest of its current block. A hint larger than that makes it
                // rent a temporary block, copy from it, and not return the last one to the pool.
                var memory = stream.GetMemory();
                var bytesRead = source.Read(memory.Span);
                if (bytesRead == 0)
                {
                    break;
                }

                stream.Advance(bytesRead);
            }

            stream.Position = 0;
            return stream;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Asynchronously reads a binary column directly into a <see cref="RecyclableMemoryStream"/> via <see cref="IBufferWriter{T}"/>,
    /// avoiding LOH allocations and intermediate buffer copies.
    /// Returns an empty stream if the column is <c>DBNull</c>.
    /// </summary>
    public static async ValueTask<RecyclableMemoryStream> GetBinaryAsStreamAsync(
        this SqlDataReader reader,
        int ordinal,
        CancellationToken cancellationToken = default)
    {
        return await GetBinaryAsStreamOrNullAsync(reader, ordinal, cancellationToken).ConfigureAwait(false)
            ?? BinaryBufferPool.GetStream(0);
    }

    /// <summary>
    /// Asynchronously reads a binary column directly into a <see cref="RecyclableMemoryStream"/> via <see cref="IBufferWriter{T}"/>,
    /// returning <see langword="null"/> without renting a stream when the column is <c>DBNull</c>.
    /// </summary>
    public static async ValueTask<RecyclableMemoryStream?> GetBinaryAsStreamOrNullAsync(
        this SqlDataReader reader,
        int ordinal,
        CancellationToken cancellationToken = default)
    {
        if (await reader.IsDBNullAsync(ordinal, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        if (TryGetBufferedArray(reader, ordinal, out var buffered))
        {
            return BinaryBufferPool.GetStream(buffered.AsSpan());
        }

        var stream = BinaryBufferPool.GetStream();
        try
        {
            await using var source = reader.GetStream(ordinal);
            while (true)
            {
                // No size hint, for the same reason as in GetBinaryAsStreamOrNull.
                var memory = stream.GetMemory();
                var bytesRead = await source.ReadAsync(memory, cancellationToken).ConfigureAwait(false);
                if (bytesRead == 0)
                {
                    break;
                }

                stream.Advance(bytesRead);
            }

            stream.Position = 0;
            return stream;
        }
        catch
        {
            await stream.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Reads a binary column into an RAII <see cref="RentedBytes"/> wrapper.
    /// With <c>SequentialAccess</c> the buffer comes from <see cref="ArrayPool{T}.Shared"/> and nothing else is allocated.
    /// Otherwise the wrapper exposes the array SqlClient already allocated for the row.
    /// Dispose the returned value to return a rented buffer to the pool.
    /// </summary>
    public static RentedBytes GetBinaryAsRentedBytes(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return default;
        }

        if (TryGetBufferedArray(reader, ordinal, out var buffered))
        {
            return buffered.Length == 0 ? default : new RentedBytes(buffered, buffered.Length, isPooled: false);
        }

        var (array, length) = ReadIntoRentedArray(reader, ordinal);
        return array.Length == 0 ? default : new RentedBytes(array, length);
    }

    /// <summary>
    /// Reads a binary column into a rented byte array.
    /// Caller MUST return the array using <see cref="ArrayPool{T}.Shared"/> when length is greater than zero.
    /// Prefer <see cref="GetBinaryAsRentedBytes"/> for RAII lifetime safety.
    /// </summary>
    public static (byte[] Array, int Length) GetBinaryAsRentedArray(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return ([], 0);
        }

        return TryGetBufferedArray(reader, ordinal, out var buffered)
            ? CopyToRentedArray(buffered)
            : ReadIntoRentedArray(reader, ordinal);
    }

    /// <summary>
    /// Reads a binary column using streaming for very large BLOBs.
    /// Returns a stream that reads directly from the reader, or <see langword="null"/> for <c>DBNull</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Stream? GetBinaryStream(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        return reader.GetStream(ordinal);
    }

    // GetBytes and GetStream copy the whole value on every call when the reader buffers rows.
    // Other column types keep using them because GetSqlBinary rejects types such as nvarchar(max).
    private static bool TryGetBufferedArray(
        SqlDataReader reader,
        int ordinal,
        [NotNullWhen(returnValue: true)] out byte[]? array)
    {
        if (SqlDataReaderAccessMode.IsSequential(reader) || reader.GetFieldType(ordinal) != typeof(byte[]))
        {
            array = null;
            return false;
        }

        array = reader.GetSqlBinary(ordinal).GetBackingArray();
        return true;
    }

    private static (byte[] Array, int Length) CopyToRentedArray(byte[] source)
    {
        if (source.Length == 0)
        {
            return ([], 0);
        }

        var array = ArrayPool<byte>.Shared.Rent(source.Length);
        source.CopyTo(array, 0);
        return (array, source.Length);
    }

    private static (byte[] Array, int Length) ReadIntoRentedArray(SqlDataReader reader, int ordinal)
    {
        var length = (int)reader.GetBytes(ordinal, 0, buffer: null, 0, 0);
        if (length == 0)
        {
            return ([], 0);
        }

        var array = ArrayPool<byte>.Shared.Rent(length);
        try
        {
            var totalRead = 0;
            while (totalRead < length)
            {
                var read = (int)reader.GetBytes(ordinal, totalRead, array, totalRead, length - totalRead);
                if (read == 0)
                {
                    break;
                }

                totalRead += read;
            }

            return (array, totalRead);
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(array);
            throw;
        }
    }
}
