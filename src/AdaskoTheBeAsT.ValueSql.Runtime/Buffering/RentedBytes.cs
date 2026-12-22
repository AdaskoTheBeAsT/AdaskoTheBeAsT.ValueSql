using System;
using System.Buffers;
using System.Runtime.CompilerServices;

namespace AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

/// <summary>
/// RAII handle over the bytes of a binary column, usually backed by an array rented from <see cref="ArrayPool{T}.Shared"/>.
/// Always dispose (e.g. with <c>using var bytes = reader.GetBinaryAsRentedBytes(ordinal);</c>)
/// to return a rented buffer to the pool.
/// </summary>
#pragma warning disable CA1815 // Override equals and operator equals on value types - RAII ownership handle should not be compared by value
public struct RentedBytes : IDisposable
#pragma warning restore CA1815
{
    private readonly bool _isPooled;
    private byte[]? _array;
    private int _length;

    internal RentedBytes(byte[]? array, int length, bool isPooled = true)
    {
        _array = array;
        _length = length;
        _isPooled = isPooled;
    }

    /// <summary>
    /// Gets the number of valid bytes in the buffer.
    /// </summary>
    public readonly int Length
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _length;
    }

    /// <summary>
    /// Gets a value indicating whether the buffer is empty (DBNull or zero-length).
    /// </summary>
    public readonly bool IsEmpty
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _length == 0;
    }

    /// <summary>
    /// Gets a read-only span over the valid bytes.
    /// </summary>
    public readonly ReadOnlySpan<byte> Span
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _array is null ? ReadOnlySpan<byte>.Empty : _array.AsSpan(0, _length);
    }

    /// <summary>
    /// Gets a read-only memory slice over the valid bytes.
    /// </summary>
    public readonly ReadOnlyMemory<byte> Memory
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _array is null ? ReadOnlyMemory<byte>.Empty : _array.AsMemory(0, _length);
    }

    /// <summary>
    /// Copies the valid bytes into a newly allocated exact-size byte array.
    /// </summary>
    public readonly byte[] ToArray()
    {
        return _length == 0 || _array is null ? [] : _array.AsSpan(0, _length).ToArray();
    }

    /// <summary>
    /// Returns a rented backing buffer to <see cref="ArrayPool{T}.Shared"/>.
    /// Safe to call multiple times on the same variable.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Dispose()
    {
        var array = _array;
        if (array is not null)
        {
            _array = null;
            _length = 0;
            if (_isPooled)
            {
                ArrayPool<byte>.Shared.Return(array);
            }
        }
    }
}
