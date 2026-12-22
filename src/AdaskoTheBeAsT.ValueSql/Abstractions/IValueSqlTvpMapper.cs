using System.Collections.Generic;
using System.Data;

namespace AdaskoTheBeAsT.ValueSql.Abstractions;

/// <summary>
/// Interface for streaming a collection through an <see cref="IDataReader"/>, mainly for SqlBulkCopy.
/// </summary>
/// <typeparam name="T">The entity type to map.</typeparam>
public interface IValueSqlTvpMapper<in T>
{
    /// <summary>
    /// Gets the SQL Server type name for this TVP (e.g., "dbo.ProductTableType").
    /// </summary>
    string SqlTypeName { get; }

    /// <summary>
    /// Creates a streaming IDataReader for the collection.
    /// Does not buffer data - streams items on demand.
    /// </summary>
    /// <remarks>
    /// Use the reader with SqlBulkCopy. It also works as a table-valued parameter, but SqlClient then allocates
    /// an 8 KB buffer for every string and binary cell. Send parameters through the generated ToSqlDataRecords instead.
    /// </remarks>
    IDataReader ToDataReader(IEnumerable<T> items);
}
