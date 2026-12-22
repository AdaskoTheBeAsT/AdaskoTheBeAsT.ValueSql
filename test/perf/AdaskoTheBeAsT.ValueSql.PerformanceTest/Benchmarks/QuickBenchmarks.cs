using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class QuickBenchmarks
{
    private const string Query1 = "SELECT TOP 1 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";
    private const string Query100 = "SELECT TOP 100 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";
    private const string Query1K = "SELECT TOP 1000 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";

    private const CommandBehavior FastBehavior = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult;

    private DatabaseSetup? _setup;
    private string _connectionString = string.Empty;
    private DbContextOptions<ProductDbContext> _dbContextOptions = new();
    private ProductStruct[] _reusableStructBuffer = [];
    private ArrayBuffer<ProductStruct> _reusableArrayBuffer = new(0);

    [BenchmarkCancellation]
    public CancellationToken CancellationToken { get; set; }

    [GlobalSetup]
    public async Task SetupAsync()
    {
        _setup = new DatabaseSetup();
        await _setup.InitializeAsync().ConfigureAwait(false);
        _connectionString = _setup.ConnectionString;
        _dbContextOptions = new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer(_connectionString)
            .Options;
        _reusableStructBuffer = new ProductStruct[1000];
        _reusableArrayBuffer = new ArrayBuffer<ProductStruct>(1024);
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        _reusableArrayBuffer.Dispose();
        if (_setup is not null)
        {
            await _setup.DisposeAsync().ConfigureAwait(false);
        }
    }

    // --- 1 row ---
    [Benchmark(Description = "ValueSql Sync - 1 row")]
    public Product? ValueSqlSync_1()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        return ValueSqlReader.QueryFirstOrDefaultSync<Product, ProductMapper>(connection, Query1, default);
    }

    [Benchmark(Description = "ValueSql Async - 1 row")]
    public async ValueTask<Product?> ValueSqlAsync_1()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        return await ValueSqlReader.QueryFirstOrDefaultAsync<Product, ProductMapper>(connection, Query1, default, cancellationToken: CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql ReadAllWithOrdinalsSync - 1 row")]
    public List<Product> ValueSqlReadAllWithOrdinalsSync_1() => ReadAllWithOrdinals(Query1, 1);

    [Benchmark(Description = "Dapper - 1 row")]
    public async Task<Product?> Dapper_1()
    {
        await using var connection = new SqlConnection(_connectionString);
        return await connection.QueryFirstOrDefaultAsync<Product>(new CommandDefinition(Query1, cancellationToken: CancellationToken)).ConfigureAwait(false);
    }

    [Benchmark(Description = "EF Core - 1 row")]
    public async Task<Product?> EfCore_1()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().FirstOrDefaultAsync(CancellationToken).ConfigureAwait(false);
    }

    // --- 100 rows ---
    [Benchmark(Description = "ValueSql ReadAllSync - 100 rows")]
    public List<Product> ValueSqlReadAllSync_100()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query100;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductMapper);
        return mapper.ReadAllSync(reader, 100);
    }

    [Benchmark(Description = "ValueSql ReadAllAsync - 100 rows")]
    public async ValueTask<List<Product>> ValueSqlReadAllAsync_100()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query100;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 100, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "Dapper - 100 rows")]
    public async Task<List<Product>> Dapper_100()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(Query100, cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - 100 rows")]
    public async Task<List<Product>> EfCore_100()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().Take(100).ToListAsync(CancellationToken).ConfigureAwait(false);
    }

    // --- 1K rows (direct comparison vs baseline + new zero-GC / dedup / struct modes) ---
    [Benchmark(Description = "ValueSql ReadAllSync - 1K rows")]
    public List<Product> ValueSqlReadAllSync_1K()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductMapper);
        return mapper.ReadAllSync(reader, 1000);
    }

    [Benchmark(Description = "ValueSql ReadAllAsync - 1K rows")]
    public async ValueTask<List<Product>> ValueSqlReadAllAsync_1K()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 1000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql ReadAllWithOrdinalsSync - 1K rows")]
    public List<Product> ValueSqlReadAllWithOrdinalsSync_1K() => ReadAllWithOrdinals(Query1K, 1000);

    [Benchmark(Description = "ValueSql Buffered - 1K rows")]
    public async ValueTask<List<Product>> ValueSqlBuffered_1K()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        return await ValueSqlBulkReader.ReadAllBufferedAsync<Product, ProductMapper>(reader, default, 1000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql Dedup Sync - 1K rows")]
    public List<ProductDedup> ValueSqlDedupSync_1K()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductDedupMapper);
        return mapper.ReadAllSync(reader, 1000);
    }

    [Benchmark(Description = "ValueSql Struct ReadAllSync - 1K rows")]
    public List<ProductStruct> ValueSqlStructSync_1K()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductStructMapper);
        return mapper.ReadAllSync(reader, 1000);
    }

    [Benchmark(Description = "ValueSql Struct ReadAllInto Span - 1K rows")]
    public int ValueSqlStructReadAllInto_1K()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductStructMapper);
        return mapper.ReadAllInto(reader, _reusableStructBuffer);
    }

    [Benchmark(Description = "ValueSql Struct ForEach Visitor - 1K rows")]
    public decimal ValueSqlStructForEach_1K()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        var visitor = default(SumPriceVisitor);
        ValueSqlReader.ForEachSync<ProductStruct, ProductStructMapper, SumPriceVisitor>(reader, default, ref visitor);
        return visitor.TotalPrice;
    }

    [Benchmark(Description = "ValueSql Struct ArrayBuffer Reuse - 1K rows")]
    public int ValueSqlStructArrayBuffer_1K()
    {
        _reusableArrayBuffer.Reset();
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        using var reader = command.ExecuteReader(FastBehavior);
        return ValueSqlReader.ReadIntoBufferSync<ProductStruct, ProductStructMapper>(reader, default, _reusableArrayBuffer);
    }

    [Benchmark(Description = "Dapper - 1K rows")]
    public async Task<List<Product>> Dapper_1K()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(Query1K, cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - 1K rows")]
    public async Task<List<Product>> EfCore_1K()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().Take(1000).ToListAsync(CancellationToken).ConfigureAwait(false);
    }

    // Without SequentialAccess, because a reordered column list could not be read by name with it.
    private List<Product> ReadAllWithOrdinals(string sql, int estimatedCount)
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader(CommandBehavior.SingleResult);
        return default(ProductMapper).ReadAllWithOrdinalsSync(reader, estimatedCount);
    }

    private struct SumPriceVisitor : IValueSqlRowVisitor<ProductStruct>
    {
        public decimal TotalPrice;

        public void Visit(in ProductStruct row)
        {
            TotalPrice += row.Price;
        }
    }
}
