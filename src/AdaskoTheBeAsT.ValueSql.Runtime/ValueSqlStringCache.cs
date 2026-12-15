using System;
using System.Buffers;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Per-query direct-mapped pooled string deduplication cache that avoids retaining duplicate
/// strings for low-cardinality columns (such as Category, Country, or Status) without polluting
/// the process-global string intern pool.
/// </summary>
public sealed class ValueSqlStringCache : IDisposable
{
    private const int SlotCount = 256;
    private const int SlotMask = SlotCount - 1;
    private const int MaxCachedLength = 128;

    private string?[] _slots;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValueSqlStringCache"/> class.
    /// </summary>
    public ValueSqlStringCache()
    {
        _slots = ArrayPool<string?>.Shared.Rent(SlotCount);
        Array.Clear(_slots, 0, SlotCount);
    }

    /// <summary>
    /// Clears all cached entries so the instance can be reused across queries.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Clear()
    {
        if (_slots.Length > 0)
        {
            Array.Clear(_slots, 0, SlotCount);
        }
    }

    /// <summary>
    /// Returns a cached <see cref="string"/> matching <paramref name="span"/>, or allocates and caches a new one.
    /// </summary>
    /// <param name="span">The character span to deduplicate.</param>
    /// <returns>A canonical string equal to <paramref name="span"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public string GetOrAdd(ReadOnlySpan<char> span)
    {
        var len = span.Length;
        if (len == 0)
        {
            return string.Empty;
        }

        if (len > MaxCachedLength)
        {
            return span.ToString();
        }

        ref var first = ref MemoryMarshal.GetReference(span);
        var hash = ComputeHash(ref first, len);
        var slot = hash & SlotMask;

        ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_slots), slot);
        var existing = entry;
        if (existing is not null && existing.Length == len && span.SequenceEqual(existing.AsSpan()))
        {
            return existing;
        }

        var created = new string(span);
        entry = created;
        return created;
    }

    /// <summary>
    /// Returns a cached <see cref="string"/> equal to <paramref name="value"/>, or caches and returns <paramref name="value"/>.
    /// Keeping a single canonical instance allows duplicate Gen0 allocations from ADO.NET to be reclaimed immediately
    /// instead of surviving into Gen1/Gen2 in materialized result lists.
    /// </summary>
    /// <param name="value">The string value read from the data reader.</param>
    /// <returns>A canonical string equal to <paramref name="value"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public string GetOrAdd(string value)
    {
        var len = value.Length;
        if (len == 0)
        {
            return string.Empty;
        }

        if (len > MaxCachedLength)
        {
            return value;
        }

        var span = value.AsSpan();
        ref var first = ref MemoryMarshal.GetReference(span);
        var hash = ComputeHash(ref first, len);
        var slot = hash & SlotMask;

        ref var entry = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_slots), slot);
        var existing = entry;
        if (existing is not null && existing.Length == len && span.SequenceEqual(existing.AsSpan()))
        {
            return existing;
        }

        entry = value;
        return value;
    }

    /// <summary>
    /// Reads a non-null string column from <paramref name="reader"/> and deduplicates it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public string GetString(SqlDataReader reader, int ordinal)
    {
        return GetOrAdd(reader.GetString(ordinal));
    }

    /// <summary>
    /// Reads a nullable string column from <paramref name="reader"/> in a single lookup and deduplicates it.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
    public string? GetNullableString(SqlDataReader reader, int ordinal)
    {
        var value = reader.GetSqlString(ordinal);
        return value.IsNull ? null : GetOrAdd(value.Value);
    }

    /// <summary>
    /// Clears and returns the backing slot array to <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    public void Dispose()
    {
        var slots = _slots;
        if (slots.Length > 0)
        {
            _slots = [];
            ArrayPool<string?>.Shared.Return(slots, clearArray: true);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ComputeHash(ref char first, int len)
    {
        var hash = ((uint)len * 0x9E3779B1u)
            ^ first
            ^ ((uint)Unsafe.Add(ref first, len - 1) << 11)
            ^ ((uint)Unsafe.Add(ref first, len >> 1) << 21);
        hash *= 0x85EBCA6Bu;
        return (int)(hash >> 24);
    }
}
