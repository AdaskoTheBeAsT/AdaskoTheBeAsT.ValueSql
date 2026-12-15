#pragma warning disable CC0001 // Use var - nint requires explicit type

using System;
using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

/// <summary>
/// High-performance reusable array buffer backed by <see cref="ArrayPool{T}.Shared"/>.
/// Supports zero-GC repeated query materialization via <see cref="Reset"/>.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public sealed class ArrayBuffer<T> : IDisposable
{
    private T[] _buffer;
    private int _count;
    private bool _disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="ArrayBuffer{T}"/> class with the specified initial capacity.
    /// </summary>
    public ArrayBuffer(int initialCapacity = 256)
    {
        if (initialCapacity < 0)
        {
            ThrowHelpers.ThrowArgumentOutOfRange(nameof(initialCapacity), "Initial capacity must be non-negative.");
        }

        _buffer = initialCapacity == 0
            ? []
            : ArrayPool<T>.Shared.Rent(initialCapacity);
        _count = 0;
    }

    /// <summary>
    /// Gets the number of items in the buffer.
    /// </summary>
    public int Count
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _count;
    }

    /// <summary>
    /// Gets the current capacity of the buffer.
    /// </summary>
    public int Capacity
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _buffer.Length;
    }

    /// <summary>
    /// Gets a read-only span of the written data.
    /// </summary>
    public ReadOnlySpan<T> WrittenSpan
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _buffer.AsSpan(0, _count);
    }

    /// <summary>
    /// Gets a read-only memory slice of the written data.
    /// </summary>
    public ReadOnlyMemory<T> WrittenMemory
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _buffer.AsMemory(0, _count);
    }

    /// <summary>
    /// Adds an item to the buffer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Add(T item)
    {
        var buffer = _buffer;
        var count = _count;
        if ((uint)count >= (uint)buffer.Length)
        {
            buffer = Grow();
        }

        Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(buffer), (nint)(uint)count) = item;
        _count = count + 1;
    }

    /// <summary>
    /// Adds multiple items to the buffer.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void AddRange(ReadOnlySpan<T> items)
    {
        EnsureCapacity(_count + items.Length);
        items.CopyTo(_buffer.AsSpan(_count));
        _count += items.Length;
    }

    /// <summary>
    /// Returns a writable span of at least <paramref name="sizeHint"/> elements starting at the current write position.
    /// Call <see cref="Advance"/> after writing.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public Span<T> GetSpan(int sizeHint = 0)
    {
        var required = sizeHint > 0 ? sizeHint : 1;
        EnsureCapacity(_count + required);
        return _buffer.AsSpan(_count);
    }

    /// <summary>
    /// Advances the written element count after writing into a span obtained from <see cref="GetSpan"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Advance(int count)
    {
        if (count < 0 || _count + count > _buffer.Length)
        {
            ThrowHelpers.ThrowArgumentOutOfRange(nameof(count));
        }

        _count += count;
    }

    /// <summary>
    /// Converts to an array. Creates a new array with exact size.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public T[] ToArray()
    {
        if (_count == 0)
        {
            return [];
        }

        var result = new T[_count];
        Array.Copy(_buffer, result, _count);
        return result;
    }

    /// <summary>
    /// Converts to a list.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public List<T> ToList()
    {
        var list = new List<T>(_count);
        if (_count > 0)
        {
            CollectionsMarshal.SetCount(list, _count);
            WrittenSpan.CopyTo(CollectionsMarshal.AsSpan(list));
        }

        return list;
    }

    /// <summary>
    /// Gets the underlying array segment.
    /// WARNING: Do not use after Dispose or Reset.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ArraySegment<T> GetArraySegment()
    {
        return new ArraySegment<T>(_buffer, 0, _count);
    }

    /// <summary>
    /// Resets the buffer for reuse without returning the backing array to the pool.
    /// Clears written slots when <typeparamref name="T"/> is or contains references so GC can reclaim them.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset()
    {
        if (_count > 0 && RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            Array.Clear(_buffer, 0, _count);
        }

        _count = 0;
    }

    /// <summary>
    /// Ensures the buffer has at least the specified capacity.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void EnsureCapacity(int capacity)
    {
        if (capacity > _buffer.Length)
        {
            GrowTo(capacity);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (!_disposed)
        {
            var buffer = _buffer;
            _buffer = [];
            _count = 0;
            _disposed = true;

            if (buffer.Length > 0)
            {
                ArrayPool<T>.Shared.Return(buffer, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<T>());
            }
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private T[] Grow()
    {
        var nextCapacity = _buffer.Length == 0 ? 16 : _buffer.Length * 2;
        return GrowTo(nextCapacity);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private T[] GrowTo(int minCapacity)
    {
        var newCapacity = Math.Max(minCapacity, _buffer.Length == 0 ? 16 : _buffer.Length * 2);
        var newBuffer = ArrayPool<T>.Shared.Rent(newCapacity);
        if (_count > 0)
        {
            Array.Copy(_buffer, newBuffer, _count);
        }

        if (_buffer.Length > 0)
        {
            ArrayPool<T>.Shared.Return(_buffer, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<T>());
        }

        _buffer = newBuffer;
        return newBuffer;
    }
}
