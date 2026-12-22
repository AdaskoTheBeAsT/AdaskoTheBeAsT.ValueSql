using System.Runtime.CompilerServices;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Stack-only enumerable that streams mapped rows synchronously from a <see cref="SqlDataReader"/>
/// with zero enumerator or collection heap allocations.
/// </summary>
/// <typeparam name="T">The mapped row type.</typeparam>
/// <typeparam name="TMapper">The value-type mapper implementation.</typeparam>
/// <param name="reader">The open reader to stream rows from.</param>
/// <param name="mapper">The mapper that converts each row.</param>
[method: MethodImpl(MethodImplOptions.AggressiveInlining)]
public readonly ref struct ValueSqlRowEnumerable<T, TMapper>(SqlDataReader reader, TMapper mapper)
    where TMapper : struct, IValueSqlMapperFast<T>
{
    private readonly SqlDataReader _reader = reader;
    private readonly TMapper _mapper = mapper;

    /// <summary>
    /// Returns a stack-only enumerator for iterating rows.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ValueSqlRowEnumerator<T, TMapper> GetEnumerator()
    {
        return new ValueSqlRowEnumerator<T, TMapper>(_reader, _mapper);
    }
}
