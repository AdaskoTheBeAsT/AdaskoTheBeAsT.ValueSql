using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Adds table-valued parameters backed by generated TVP mappers.
/// </summary>
public static class SqlParameterCollectionExtensions
{
    /// <summary>
    /// Adds a <see cref="SqlDbType.Structured"/> parameter that streams <paramref name="items"/> as <c>SqlDataRecord</c> rows.
    /// An empty collection is sent as a table without rows.
    /// </summary>
    /// <typeparam name="T">The row type.</typeparam>
    /// <typeparam name="TMapper">The generated TVP mapper type.</typeparam>
    /// <param name="parameters">The parameters of the command.</param>
    /// <param name="parameterName">The parameter name, for example <c>@Items</c>.</param>
    /// <param name="items">The rows to send. A sequence that is not a collection is copied to a list first.</param>
    /// <param name="mapper">The generated TVP mapper, for example <c>default(ProductTvpMapper)</c>.</param>
    /// <returns>The added parameter.</returns>
    /// <example>
    /// <code>
    /// command.Parameters.AddTableValuedParameter("@Items", products, default(ProductTvpMapper));
    /// </code>
    /// </example>
    public static SqlParameter AddTableValuedParameter<T, TMapper>(
        this SqlParameterCollection parameters,
        string parameterName,
        IEnumerable<T> items,
        TMapper mapper)
        where TMapper : IValueSqlTvpMapperFast<T>
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentException.ThrowIfNullOrEmpty(parameterName);
        ArgumentNullException.ThrowIfNull(items);

        // SqlClient enumerates the records twice (first for the column metadata), so a lazy query would run twice.
        var rows = items as IReadOnlyCollection<T> ?? [.. items];

        return parameters.Add(
            new SqlParameter(parameterName, SqlDbType.Structured)
            {
                TypeName = mapper.SqlTypeName,

                // SqlClient throws for an empty record sequence and sends null as a table without rows.
                Value = rows.Count == 0 ? null : mapper.ToSqlDataRecords(rows),
            });
    }
}
