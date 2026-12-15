#pragma warning disable CC0001 // Use var - nint requires explicit type

using System;
using System.Collections.Generic;
using System.Data;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// High-performance data reader utilities optimized for .NET 10 and .NET 11.
/// </summary>
public static class ValueSqlReader
{
    private const int DefaultEstimatedCount = 16;

    /// <summary>
    /// Executes a query asynchronously and reads all rows into a list.
    /// </summary>
    public static async ValueTask<List<T>> QueryAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        ValueSqlOptions? options = null,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        options ??= ValueSqlOptions.Default;

        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(options.ToCommandBehavior(), cancellationToken).ConfigureAwait(false);

        var estimatedCount = options.EstimatedRowCount > 0 ? options.EstimatedRowCount : DefaultEstimatedCount;
        return await ReadAllAsync<T, TMapper>(reader, mapper, estimatedCount, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a query synchronously and reads all rows into a list.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    [SkipLocalsInit]
    public static List<T> QuerySync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        ValueSqlOptions? options = null)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        options ??= ValueSqlOptions.Default;

        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        using var reader = command.ExecuteReader(options.ToCommandBehavior());

        var estimatedCount = options.EstimatedRowCount > 0 ? options.EstimatedRowCount : DefaultEstimatedCount;
        return ReadAllSync<T, TMapper>(reader, mapper, estimatedCount);
    }

    /// <summary>
    /// Executes a query and returns the first row or <c>null</c>.
    /// </summary>
    public static async ValueTask<T?> QueryFirstOrDefaultAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        CancellationToken cancellationToken = default)
        where T : class
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow,
            cancellationToken).ConfigureAwait(false);

        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return mapper.MapFast(reader);
        }

        return null;
    }

    /// <summary>
    /// Synchronous query execution returning the first row or <c>null</c>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static T? QueryFirstOrDefaultSync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper)
        where T : class
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        using var reader = command.ExecuteReader(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow);

        if (reader.Read())
        {
            return mapper.MapFast(reader);
        }

        return null;
    }

    /// <summary>
    /// Reads all rows asynchronously into a list in a single pass with no intermediate buffer copy.
    /// </summary>
    public static ValueTask<List<T>> ReadAllAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int estimatedCount = DefaultEstimatedCount,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadAllBufferedAsync<T, TMapper>(reader, mapper, estimatedCount, cancellationToken);
    }

    /// <summary>
    /// Reads all rows synchronously into a list in a single pass using direct <c>CollectionsMarshal</c> writes.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static List<T> ReadAllSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        int estimatedCount = DefaultEstimatedCount)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadAllBufferedSync<T, TMapper>(reader, mapper, estimatedCount);
    }

    /// <summary>
    /// Returns a zero-allocation stack-only enumerable for iterating mapped rows synchronously.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ValueSqlRowEnumerable<T, TMapper> EnumerateSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return new ValueSqlRowEnumerable<T, TMapper>(reader, mapper);
    }

    /// <summary>
    /// Reads up to <paramref name="destination"/>.Length rows synchronously into a caller-supplied span
    /// with zero collection allocations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ReadIntoSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        Span<T> destination)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadIntoSync(reader, mapper, destination);
    }

    /// <summary>
    /// Reads up to <paramref name="destination"/>.Length rows asynchronously into a caller-supplied memory buffer
    /// with zero collection allocations.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ValueTask<int> ReadIntoAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        Memory<T> destination,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadIntoAsync(reader, mapper, destination, cancellationToken);
    }

    /// <summary>
    /// Reads all remaining rows synchronously into a reusable <see cref="ArrayBuffer{T}"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ReadIntoBufferSync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        ArrayBuffer<T> buffer)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadIntoBufferSync(reader, mapper, buffer);
    }

    /// <summary>
    /// Reads all remaining rows asynchronously into a reusable <see cref="ArrayBuffer{T}"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ValueTask<int> ReadIntoBufferAsync<T, TMapper>(
        SqlDataReader reader,
        TMapper mapper,
        ArrayBuffer<T> buffer,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return ValueSqlBulkReader.ReadIntoBufferAsync(reader, mapper, buffer, cancellationToken);
    }

    /// <summary>
    /// Iterates all rows synchronously, passing each mapped row to a zero-allocation struct visitor.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static int ForEachSync<T, TMapper, TVisitor>(
        SqlDataReader reader,
        TMapper mapper,
        ref TVisitor visitor)
        where TMapper : struct, IValueSqlMapperFast<T>
        where TVisitor : struct, IValueSqlRowVisitor<T>
    {
        return ValueSqlBulkReader.ForEachSync<T, TMapper, TVisitor>(reader, mapper, ref visitor);
    }

    /// <summary>
    /// Executes a query and returns the first row, or <c>null</c>, for value-type (struct/record struct) entities.
    /// </summary>
    public static async ValueTask<T?> QueryFirstOrDefaultStructAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        CancellationToken cancellationToken = default)
        where T : struct
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        await using var reader = await command.ExecuteReaderAsync(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow,
            cancellationToken).ConfigureAwait(false);

        if (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            return mapper.MapFast(reader);
        }

        return null;
    }

    /// <summary>
    /// Synchronous first-row query, or <c>null</c>, for value-type (struct/record struct) entities.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static T? QueryFirstOrDefaultStructSync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper)
        where T : struct
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        using var reader = command.ExecuteReader(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow);

        if (reader.Read())
        {
            return mapper.MapFast(reader);
        }

        return null;
    }

    /// <summary>
    /// Executes a paged query with total count using the <c>NextResult</c> pattern in a single round-trip.
    /// SQL should contain two result sets: data query first, then <c>COUNT(*)</c>.
    /// </summary>
    public static ValueTask<PagedResult<T>> QueryPagedAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        Action<SqlCommand>? configureCommand = null,
        int estimatedPageSize = 50,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return QueryPagedCoreAsync<T, TMapper>(
            connection,
            sql,
            mapper,
            addPagingParameters: false,
            skip: 0,
            take: 0,
            configureCommand,
            estimatedPageSize,
            cancellationToken);
    }

    /// <summary>
    /// Executes a paged query with typed <c>@skip</c> and <c>@take</c> parameters without closure allocation.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ValueTask<PagedResult<T>> QueryPagedAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        int skip,
        int take,
        Action<SqlCommand>? configureCommand = null,
        CancellationToken cancellationToken = default)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return QueryPagedCoreAsync<T, TMapper>(
            connection,
            sql,
            mapper,
            addPagingParameters: true,
            skip,
            take,
            configureCommand,
            take,
            cancellationToken);
    }

    /// <summary>
    /// Synchronous paged query with total count using the <c>NextResult</c> pattern.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static PagedResult<T> QueryPagedSync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        Action<SqlCommand>? configureCommand = null,
        int estimatedPageSize = 50)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return QueryPagedCoreSync<T, TMapper>(
            connection,
            sql,
            mapper,
            addPagingParameters: false,
            skip: 0,
            take: 0,
            configureCommand,
            estimatedPageSize);
    }

    /// <summary>
    /// Synchronous paged query with typed <c>@skip</c> and <c>@take</c> parameters without closure allocation.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    [SkipLocalsInit]
    public static PagedResult<T> QueryPagedSync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        int skip,
        int take,
        Action<SqlCommand>? configureCommand = null)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        return QueryPagedCoreSync<T, TMapper>(
            connection,
            sql,
            mapper,
            addPagingParameters: true,
            skip,
            take,
            configureCommand,
            take);
    }

    private static async ValueTask<PagedResult<T>> QueryPagedCoreAsync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        bool addPagingParameters,
        int skip,
        int take,
        Action<SqlCommand>? configureCommand,
        int estimatedPageSize,
        CancellationToken cancellationToken)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var command = connection.CreateCommand();
        command.CommandText = sql;

        if (addPagingParameters)
        {
            AddInt32Parameter(command, "@skip", skip);
            AddInt32Parameter(command, "@take", take);
        }

        configureCommand?.Invoke(command);

        // SequentialAccess without SingleResult so NextResultAsync can read the COUNT(*) result set.
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, cancellationToken)
            .ConfigureAwait(false);

        var items = await ReadAllAsync<T, TMapper>(reader, mapper, estimatedPageSize, cancellationToken)
            .ConfigureAwait(false);

        var totalCount = 0;
        if (await reader.NextResultAsync(cancellationToken).ConfigureAwait(false) &&
            await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
        {
            totalCount = reader.GetInt32(0);
        }

        return new PagedResult<T>(items, totalCount);
    }

    [SkipLocalsInit]
    private static PagedResult<T> QueryPagedCoreSync<T, TMapper>(
        SqlConnection connection,
        string sql,
        TMapper mapper,
        bool addPagingParameters,
        int skip,
        int take,
        Action<SqlCommand>? configureCommand,
        int estimatedPageSize)
        where TMapper : struct, IValueSqlMapperFast<T>
    {
        if (connection.State != ConnectionState.Open)
        {
            connection.Open();
        }

        using var command = connection.CreateCommand();
        command.CommandText = sql;

        if (addPagingParameters)
        {
            AddInt32Parameter(command, "@skip", skip);
            AddInt32Parameter(command, "@take", take);
        }

        configureCommand?.Invoke(command);

        using var reader = command.ExecuteReader(CommandBehavior.SequentialAccess);

        var items = ReadAllSync<T, TMapper>(reader, mapper, estimatedPageSize);

        var totalCount = 0;
        if (reader.NextResult() && reader.Read())
        {
            totalCount = reader.GetInt32(0);
        }

        return new PagedResult<T>(items, totalCount);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void AddInt32Parameter(SqlCommand command, string name, int value)
    {
        command.Parameters.Add(name, SqlDbType.Int).Value = value;
    }
}
