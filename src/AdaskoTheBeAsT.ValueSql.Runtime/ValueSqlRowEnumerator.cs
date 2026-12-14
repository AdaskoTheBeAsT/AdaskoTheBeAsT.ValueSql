using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Stack-only enumerator that reads and maps rows from a <see cref="SqlDataReader"/> on demand
/// without heap allocation.
/// </summary>
/// <typeparam name="T">The mapped row type.</typeparam>
/// <typeparam name="TMapper">The value-type mapper implementation.</typeparam>
public ref struct ValueSqlRowEnumerator<T, TMapper>
    where TMapper : struct, IValueSqlMapperFast<T>
{
    private readonly SqlDataReader _reader;
    private readonly TMapper _mapper;
    private T _current;

    /// <summary>
    /// Initializes a new instance of the <see cref="ValueSqlRowEnumerator{T, TMapper}"/> struct.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueSqlRowEnumerator(SqlDataReader reader, TMapper mapper)
    {
        _reader = reader;
        _mapper = mapper;
        _current = default!;
    }

    /// <summary>
    /// Gets the current mapped row.
    /// </summary>
    public readonly T Current
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get => _current;
    }

    /// <summary>
    /// Advances the reader to the next row and maps it into <see cref="Current"/>.
    /// </summary>
    /// <returns><c>true</c> if another row was read; otherwise, <c>false</c>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool MoveNext()
    {
        if (!_reader.Read())
        {
            return false;
        }

        _current = _mapper.MapFast(_reader);
        return true;
    }
}
