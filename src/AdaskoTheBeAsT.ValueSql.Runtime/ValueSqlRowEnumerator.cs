using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Stack-only enumerator that reads and maps rows from a <see cref="SqlDataReader"/> on demand
/// without heap allocation.
/// </summary>
/// <typeparam name="T">The mapped row type.</typeparam>
/// <typeparam name="TMapper">The value-type mapper implementation.</typeparam>
/// <param name="reader">The open reader to read rows from.</param>
/// <param name="mapper">The mapper that converts each row.</param>
[method: MethodImpl(MethodImplOptions.AggressiveInlining)]
public ref struct ValueSqlRowEnumerator<T, TMapper>(SqlDataReader reader, TMapper mapper)
    where TMapper : struct, IValueSqlMapperFast<T>
{
    private readonly SqlDataReader _reader = reader;
    private readonly TMapper _mapper = mapper;
    private T _current = default!;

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
    /// <returns><see langword="true"/> if another row was read; otherwise, <see langword="false"/>.</returns>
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
