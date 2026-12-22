using System;
using System.Buffers;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.IO;

namespace AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

/// <summary>
/// Extension methods for efficient zero-copy binary reading from <see cref="SqlDataReader"/>.
/// </summary>
public static class BinaryReaderExtensions
{
    private const int ChunkSize = 64 * 1024;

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

        var stream = BinaryBufferPool.GetStream();
        try
        {
            using var source = reader.GetStream(ordinal);
            while (true)
            {
                var memory = stream.GetMemory(ChunkSize);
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

        var stream = BinaryBufferPool.GetStream();
        try
        {
            await using var source = reader.GetStream(ordinal);
            while (true)
            {
                var memory = stream.GetMemory(ChunkSize);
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
    /// Reads a binary column into an RAII <see cref="RentedBytes"/> wrapper backed by <see cref="ArrayPool{T}.Shared"/>.
    /// Dispose the returned value to return the buffer to the pool.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RentedBytes GetBinaryAsRentedBytes(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return default;
        }

        var length = (int)reader.GetBytes(ordinal, 0, buffer: null, 0, 0);
        if (length == 0)
        {
            return default;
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

            return new RentedBytes(array, totalRead);
        }
        catch
        {
            ArrayPool<byte>.Shared.Return(array);
            throw;
        }
    }

    /// <summary>
    /// Reads a binary column into a rented byte array.
    /// Caller MUST return the array using <see cref="ArrayPool{T}.Shared"/> when length is greater than zero.
    /// Prefer <see cref="GetBinaryAsRentedBytes"/> for RAII lifetime safety.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static (byte[] Array, int Length) GetBinaryAsRentedArray(
        this SqlDataReader reader,
        int ordinal)
    {
        if (reader.IsDBNull(ordinal))
        {
            return ([], 0);
        }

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
}
