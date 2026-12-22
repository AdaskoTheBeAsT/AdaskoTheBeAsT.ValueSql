#pragma warning disable CC0001 // Use var - nint requires explicit type

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using Microsoft.Data.SqlClient;
using Microsoft.IO;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// High-performance bulk reader using single-pass <see cref="CollectionsMarshal"/> direct fills,
/// zero-GC destination span/buffer APIs, struct visitors, and <see cref="RecyclableMemoryStream"/> BLOB streaming.
/// </summary>
public static class ValueSqlBulkReader
{
    private const int DefaultBulkCapacity = 64;

    /// <summary>
    /// Reads all rows asynchronously into a <see cref="List{T}"/> in a single pass with no intermediate buffer copy.
    /// </summary>
    public static async ValueTask<List<T>> ReadAllBufferedAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int estimatedCount = DefaultBulkCapacity,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        var capacity = estimatedCount > 0 ? estimatedCount : DefaultBulkCapacity;
        var list = new List<T>(capacity);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(mapper.MapFast(reader));
        }

        return list;
    }

    /// <summary>
    /// Reads all rows synchronously into a <see cref="List{T}"/> in a single pass using direct
    /// <see cref="CollectionsMarshal"/> writes with no intermediate buffer copy.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static List<T> ReadAllBufferedSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int estimatedCount = DefaultBulkCapacity)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        var capacity = estimatedCount > 0 ? estimatedCount : DefaultBulkCapacity;
        var list = new List<T>(capacity);
        var count = 0;

        try
        {
            CollectionsMarshal.SetCount(list, capacity);
            var span = CollectionsMarshal.AsSpan(list);
#pragma warning disable IDE0007 // `ref var` infers `T?`, which fails with CS8619 when the reference is reassigned below
            ref T dataRef = ref MemoryMarshal.GetReference(span);
#pragma warning restore IDE0007

            while (reader.Read())
            {
                if ((uint)count >= (uint)capacity)
                {
                    span = GrowList(list, capacity);
                    capacity = span.Length;
                    dataRef = ref MemoryMarshal.GetReference(span);
                }

                Unsafe.Add(ref dataRef, (nint)(uint)count) = mapper.MapFast(reader);
                count++;
            }
        }
        finally
        {
            if (list.Count != count)
            {
                CollectionsMarshal.SetCount(list, count);
            }
        }

        return list;
    }

    /// <summary>
    /// Reads up to <paramref name="destination"/>.Length rows synchronously into a caller-supplied span
    /// with zero collection allocations. Call repeatedly in a loop to process arbitrarily large result sets in chunks.
    /// </summary>
    /// <returns>The number of rows written into <paramref name="destination"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static int ReadIntoSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        Span<T> destination)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        var length = destination.Length;
        if (length == 0)
        {
            return 0;
        }

        ref var dataRef = ref MemoryMarshal.GetReference(destination);
        var count = 0;

        while (count < length && reader.Read())
        {
            Unsafe.Add(ref dataRef, (nint)(uint)count) = mapper.MapFast(reader);
            count++;
        }

        return count;
    }

    /// <summary>
    /// Reads up to <paramref name="destination"/>.Length rows asynchronously into a caller-supplied memory buffer
    /// with zero collection allocations.
    /// </summary>
    /// <returns>The number of rows written into <paramref name="destination"/>.</returns>
    public static async ValueTask<int> ReadIntoAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        Memory<T> destination,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        var length = destination.Length;
        if (length == 0)
        {
            return 0;
        }

        var count = 0;
        while (count < length && await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            destination.Span[count++] = mapper.MapFast(reader);
        }

        return count;
    }

    /// <summary>
    /// Reads all remaining rows synchronously into a reusable <see cref="ArrayBuffer{T}"/>.
    /// </summary>
    /// <returns>The number of rows appended to <paramref name="buffer"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static int ReadIntoBufferSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        ArrayBuffer<T> buffer)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        ThrowHelpers.ValidateNotNull(buffer, nameof(buffer));

        var added = 0;
        while (reader.Read())
        {
            buffer.Add(mapper.MapFast(reader));
            added++;
        }

        return added;
    }

    /// <summary>
    /// Reads all remaining rows asynchronously into a reusable <see cref="ArrayBuffer{T}"/>.
    /// </summary>
    /// <returns>The number of rows appended to <paramref name="buffer"/>.</returns>
    public static async ValueTask<int> ReadIntoBufferAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        ArrayBuffer<T> buffer,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        ThrowHelpers.ValidateNotNull(buffer, nameof(buffer));

        var added = 0;
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            buffer.Add(mapper.MapFast(reader));
            added++;
        }

        return added;
    }

    /// <summary>
    /// Iterates all rows synchronously, passing each mapped row to a zero-allocation struct visitor.
    /// </summary>
    /// <returns>The number of rows visited.</returns>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static int ForEachSync<T, TMapper, TVisitor>(
        SqlDataReader reader,
        TMapper mapper,
        ref TVisitor visitor)
        where TMapper : struct, IValueSqlMapperFast<T>
        where TVisitor : struct, IValueSqlRowVisitor<T>
    {
        var count = 0;
        while (reader.Read())
        {
            var row = mapper.MapFast(reader);
            visitor.Visit(in row);
            count++;
        }

        return count;
    }

    /// <summary>
    /// Streams results without buffering entire result set.
    /// Best for very large result sets.
    /// </summary>
    public static async IAsyncEnumerable<T> StreamAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            yield return mapper.MapFast(reader);
        }
    }

    /// <summary>
    /// Reads binary column data efficiently using <see cref="RecyclableMemoryStream"/>.
    /// Best for large BLOB columns to avoid LOH allocations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static RecyclableMemoryStream ReadBinaryColumn(SqlDataReader reader, int ordinal)
    {
        return reader.GetBinaryAsStream(ordinal);
    }

    /// <summary>
    /// Reads multiple rows with binary columns efficiently.
    /// Uses <see cref="RecyclableMemoryStream"/> for each binary value.
    /// </summary>
    public static async ValueTask<List<(T Entity, RecyclableMemoryStream BinaryData)>> ReadAllWithBinaryAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int binaryOrdinal,
        int estimatedCount = 100,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        var results = new List<(T, RecyclableMemoryStream)>(estimatedCount);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            var entity = mapper.MapFast(reader);
            var binaryStream = await reader.GetBinaryAsStreamAsync(binaryOrdinal, cancellationToken).ConfigureAwait(false);
            results.Add((entity, binaryStream));
        }

        return results;
    }

    /// <summary>
    /// Reads with an expected count using direct <see cref="CollectionsMarshal"/> writes.
    /// <paramref name="expectedCount"/> is a capacity hint (e.g. from COUNT(*) or ROWCOUNT):
    /// fewer rows are trimmed (even if an exception is thrown) and extra rows are still appended.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static List<T> ReadAllWithKnownCountSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int expectedCount)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (expectedCount < 0)
        {
            ThrowHelpers.ThrowArgumentOutOfRange(nameof(expectedCount), "Expected count must be non-negative.");
        }

        if (expectedCount == 0)
        {
            return ReadAllBufferedSync<T, TMapper>(reader, mapper);
        }

        var list = new List<T>(expectedCount);
        var index = 0;

        try
        {
            CollectionsMarshal.SetCount(list, expectedCount);
            ref var dataRef = ref MemoryMarshal.GetReference(CollectionsMarshal.AsSpan(list));

            while (index < expectedCount && reader.Read())
            {
                Unsafe.Add(ref dataRef, (nint)(uint)index) = mapper.MapFast(reader);
                index++;
            }
        }
        finally
        {
            if (index < expectedCount)
            {
                CollectionsMarshal.SetCount(list, index);
            }
        }

        if (index < expectedCount)
        {
            return list;
        }

        while (reader.Read())
        {
            list.Add(mapper.MapFast(reader));
        }

        return list;
    }

    /// <summary>
    /// Async version of <see cref="ReadAllWithKnownCountSync{T, TMapper}"/>.
    /// Writes directly into <see cref="List{T}"/> in a single pass with no intermediate buffer copy.
    /// </summary>
    public static async ValueTask<List<T>> ReadAllWithKnownCountAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int expectedCount,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (expectedCount < 0)
        {
            ThrowHelpers.ThrowArgumentOutOfRange(nameof(expectedCount), "Expected count must be non-negative.");
        }

        var list = new List<T>(expectedCount);

        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            list.Add(mapper.MapFast(reader));
        }

        return list;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Span<T> GrowList<T>(List<T> list, int currentCapacity)
    {
        var nextCapacity = currentCapacity < 16 ? 16 : currentCapacity * 2;
        CollectionsMarshal.SetCount(list, nextCapacity);
        return CollectionsMarshal.AsSpan(list);
    }
}
