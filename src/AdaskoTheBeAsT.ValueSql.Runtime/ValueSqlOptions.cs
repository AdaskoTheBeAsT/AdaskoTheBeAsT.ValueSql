using System.Data;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Immutable configuration options for ValueSql query execution.
/// </summary>
public sealed class ValueSqlOptions
{
    /// <summary>
    /// Gets the default options instance.
    /// Enables <see cref="CommandBehavior.SequentialAccess"/> and <see cref="CommandBehavior.SingleResult"/>,
    /// which matches forward-only generated mappers and avoids per-row async state-machine allocations in SqlClient.
    /// </summary>
    public static ValueSqlOptions Default { get; } = new()
    {
        UseSequentialAccess = true,
        UseSingleResult = true,
    };

    /// <summary>
    /// Gets options with random-access row buffering enabled (disables <see cref="CommandBehavior.SequentialAccess"/>).
    /// Use when reading columns out of ordinal order (e.g. reordered <c>SELECT *</c> with <c>MapWithOrdinals</c>).
    /// </summary>
    public static ValueSqlOptions Buffered { get; } = new()
    {
        UseSequentialAccess = false,
        UseSingleResult = true,
    };

    /// <summary>
    /// Gets options optimized for streaming large result sets and BLOBs.
    /// </summary>
    public static ValueSqlOptions Streaming { get; } = new()
    {
        UseSequentialAccess = true,
        UseSingleResult = true,
    };

    /// <summary>
    /// Gets options optimized for single-row queries.
    /// Uses <see cref="CommandBehavior.SequentialAccess"/>, <see cref="CommandBehavior.SingleResult"/>,
    /// and <see cref="CommandBehavior.SingleRow"/> hints.
    /// </summary>
    public static ValueSqlOptions SingleRow { get; } = new()
    {
        UseSequentialAccess = true,
        UseSingleResult = true,
        UseSingleRow = true,
    };

    /// <summary>
    /// Gets a value indicating whether to use <see cref="CommandBehavior.SequentialAccess"/>.
    /// Default on <see cref="Default"/>: true.
    /// </summary>
    public bool UseSequentialAccess { get; init; }

    /// <summary>
    /// Gets a value indicating whether to use <see cref="CommandBehavior.SingleResult"/>.
    /// Default on <see cref="Default"/>: true.
    /// </summary>
    public bool UseSingleResult { get; init; }

    /// <summary>
    /// Gets a value indicating whether to use <see cref="CommandBehavior.SingleRow"/>.
    /// </summary>
    public bool UseSingleRow { get; init; }

    /// <summary>
    /// Gets a value indicating whether to close the connection after reading.
    /// </summary>
    public bool CloseConnection { get; init; }

    /// <summary>
    /// Gets the estimated row count for pre-allocating collections.
    /// Default: 0 (uses runtime default capacity hint).
    /// </summary>
    public int EstimatedRowCount { get; init; }

    /// <summary>
    /// Builds the <see cref="CommandBehavior"/> flags based on current options.
    /// </summary>
    public CommandBehavior ToCommandBehavior()
    {
        var behavior = CommandBehavior.Default;

        if (UseSequentialAccess)
        {
            behavior |= CommandBehavior.SequentialAccess;
        }

        if (UseSingleResult)
        {
            behavior |= CommandBehavior.SingleResult;
        }

        if (UseSingleRow)
        {
            behavior |= CommandBehavior.SingleRow;
        }

        if (CloseConnection)
        {
            behavior |= CommandBehavior.CloseConnection;
        }

        return behavior;
    }
}
