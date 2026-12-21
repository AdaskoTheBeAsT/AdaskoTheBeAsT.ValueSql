using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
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
    private const string Query10 = "SELECT TOP 10 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";
    private const string Query100 = "SELECT TOP 100 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";
    private const string Query1K = "SELECT TOP 1000 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";

    private const CommandBehavior FastBehavior = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult;

    private DatabaseSetup? _setup;
    private string _connectionString = string.Empty;
    private DbContextOptions<ProductDbContext> _dbContextOptions = new DbContextOptions<ProductDbContext>();
    private ProductStruct[] _reusableStructBuffer = [];
    private ArrayBuffer<ProductStruct> _reusableArrayBuffer = new(0);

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
        await connection.OpenAsync().ConfigureAwait(false);
        return await ValueSqlReader.QueryFirstOrDefaultAsync<Product, ProductMapper>(connection, Query1, default).ConfigureAwait(false);
    }

    [Benchmark(Description = "Dapper - 1 row")]
    public async Task<Product?> Dapper_1()
    {
        await using var connection = new SqlConnection(_connectionString);
        return await connection.QueryFirstOrDefaultAsync<Product>(Query1).ConfigureAwait(false);
    }

    [Benchmark(Description = "EF Core - 1 row")]
    public async Task<Product?> EfCore_1()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().FirstOrDefaultAsync().ConfigureAwait(false);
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
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query100;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 100).ConfigureAwait(false);
    }

    [Benchmark(Description = "Dapper - 100 rows")]
    public async Task<List<Product>> Dapper_100()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(Query100).ConfigureAwait(false);
        return result.ToList();
    }

    [Benchmark(Description = "EF Core - 100 rows")]
    public async Task<List<Product>> EfCore_100()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().Take(100).ToListAsync().ConfigureAwait(false);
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
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 1000).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql Buffered - 1K rows")]
    public async ValueTask<List<Product>> ValueSqlBuffered_1K()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync().ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query1K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior).ConfigureAwait(false);
        return await ValueSqlBulkReader.ReadAllBufferedAsync<Product, ProductMapper>(reader, default, 1000).ConfigureAwait(false);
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
        var result = await connection.QueryAsync<Product>(Query1K).ConfigureAwait(false);
        return result.ToList();
    }

    [Benchmark(Description = "EF Core - 1K rows")]
    public async Task<List<Product>> EfCore_1K()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().Take(1000).ToListAsync().ConfigureAwait(false);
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
