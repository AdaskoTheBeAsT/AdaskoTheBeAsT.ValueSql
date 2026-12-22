using System;
using System.Data;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
public class LobBenchmarks
{
    private const string SmallValues = "SELECT Content FROM dbo.SmallBlob";
    private const string LargeValues = "SELECT Content FROM dbo.LargeBlob";
    private const string LargeText = "SELECT Content FROM dbo.LargeText";
    private const CommandBehavior Sequential = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult;
    private const CommandBehavior Buffered = CommandBehavior.SingleResult;

    private DatabaseSetup? _setup;
    private string _connectionString = string.Empty;

    [GlobalSetup]
    public async Task SetupAsync()
    {
        _setup = new DatabaseSetup();
        await _setup.InitializeAsync().ConfigureAwait(false);
        _connectionString = _setup.ConnectionString;
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        if (_setup is not null)
        {
            await _setup.DisposeAsync().ConfigureAwait(false);
        }
    }

    [Benchmark(Description = "GetFieldValue<byte[]> - 200 x 4 KB")]
    public long GetFieldValue_Small() => Read(SmallValues, Sequential, static reader => reader.GetFieldValue<byte[]>(0).Length);

    [Benchmark(Description = "GetBytesFast - 200 x 4 KB")]
    public long GetBytesFast_Small() => Read(SmallValues, Sequential, static reader => reader.GetBytesFast(0).Length);

    [Benchmark(Description = "GetFieldValue<byte[]> - 20 x 200 KB")]
    public long GetFieldValue_Large() => Read(LargeValues, Sequential, static reader => reader.GetFieldValue<byte[]>(0).Length);

    [Benchmark(Description = "GetBytesFast - 20 x 200 KB")]
    public long GetBytesFast_Large() => Read(LargeValues, Sequential, static reader => reader.GetBytesFast(0).Length);

    [Benchmark(Description = "GetBinaryAsRentedBytes (SequentialAccess) - 20 x 200 KB")]
    public long RentedBytes_Sequential() => Read(LargeValues, Sequential, ReadRentedBytes);

    [Benchmark(Description = "GetBinaryAsRentedBytes (buffered) - 20 x 200 KB")]
    public long RentedBytes_Buffered() => Read(LargeValues, Buffered, ReadRentedBytes);

    [Benchmark(Description = "GetBinaryAsStream (SequentialAccess) - 20 x 200 KB")]
    public long Stream_Sequential() => Read(LargeValues, Sequential, ReadStream);

    [Benchmark(Description = "GetBinaryAsStream (buffered) - 20 x 200 KB")]
    public long Stream_Buffered() => Read(LargeValues, Buffered, ReadStream);

    [Benchmark(Description = "Async nvarchar(max) (SequentialAccess) - 1 x 5 MB")]
    public Task<int> TextAsync_Sequential() => ReadTextAsync(Sequential);

    [Benchmark(Description = "Async nvarchar(max) (buffered) - 1 x 5 MB")]
    public Task<int> TextAsync_Buffered() => ReadTextAsync(Buffered);

    private static long ReadRentedBytes(SqlDataReader reader)
    {
        using var bytes = reader.GetBinaryAsRentedBytes(0);
        return bytes.Length;
    }

    private static long ReadStream(SqlDataReader reader)
    {
        using var stream = reader.GetBinaryAsStream(0);
        return stream.Length;
    }

    private long Read(string sql, CommandBehavior behavior, Func<SqlDataReader, long> readValue)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader(behavior);
        var total = 0L;
        while (reader.Read())
        {
            total += readValue(reader);
        }

        return total;
    }

    private async Task<int> ReadTextAsync(CommandBehavior behavior)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = LargeText;
        await using var reader = await command.ExecuteReaderAsync(behavior).ConfigureAwait(false);
        return await reader.ReadAsync().ConfigureAwait(false) ? reader.GetString(0).Length : 0;
    }
}
