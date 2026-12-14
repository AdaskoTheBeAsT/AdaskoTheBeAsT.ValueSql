using System;
using System.Collections;
using System.Collections.Generic;

namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

/// <summary>
/// An immutable array wrapper with structural (per-element) equality, suitable for
/// incremental generator pipeline models where caching relies on value semantics.
/// </summary>
/// <typeparam name="T">The element type.</typeparam>
public readonly struct EquatableArray<T>
    : IEquatable<EquatableArray<T>>, IReadOnlyList<T>
    where T : IEquatable<T>
{
    private readonly T[]? _array;

    public EquatableArray(T[] array)
    {
        _array = array;
    }

    public int Count => _array?.Length ?? 0;

    public T this[int index] => (_array ?? Array.Empty<T>())[index];

    public static bool operator ==(EquatableArray<T> left, EquatableArray<T> right) => left.Equals(right);

    public static bool operator !=(EquatableArray<T> left, EquatableArray<T> right) => !left.Equals(right);

    public bool Equals(EquatableArray<T> other)
    {
        var self = _array ?? Array.Empty<T>();
        var that = other._array ?? Array.Empty<T>();

        if (ReferenceEquals(self, that))
        {
            return true;
        }

        if (self.Length != that.Length)
        {
            return false;
        }

        for (var i = 0; i < self.Length; i++)
        {
            if (!self[i].Equals(that[i]))
            {
                return false;
            }
        }

        return true;
    }

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var array = _array;
        if (array == null)
        {
            return 0;
        }

        unchecked
        {
            var hash = 17;
            for (var i = 0; i < array.Length; i++)
            {
                hash = (hash * 31) + (array[i]?.GetHashCode() ?? 0);
            }

            return hash;
        }
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)(_array ?? Array.Empty<T>())).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
