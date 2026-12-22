using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
[RankColumn]
public class LargeDatasetBenchmarks
{
    private const CommandBehavior FastBehavior = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult;
    private const string Query10K = "SELECT TOP 10000 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";
    private const string Query100K = "SELECT Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";

    private DatabaseSetup? _setup;
    private string _connectionString = string.Empty;
    private DbContextOptions<ProductDbContext> _dbContextOptions = new();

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
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        if (_setup is not null)
        {
            await _setup.DisposeAsync().ConfigureAwait(false);
        }
    }

    [Benchmark(Description = "ValueSql ReadAllSync - 10K rows")]
    public List<Product> ValueSql_Select10KSync()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query10K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductMapper);
        return mapper.ReadAllSync(reader, 10000);
    }

    [Benchmark(Description = "ValueSql ReadAllAsync - 10K rows")]
    public async ValueTask<List<Product>> ValueSql_Select10KAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query10K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 10000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql Struct Sync - 10K rows")]
    public List<ProductStruct> ValueSql_Select10KStructSync()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query10K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductStructMapper);
        return mapper.ReadAllSync(reader, 10000);
    }

    [Benchmark(Description = "Dapper - 10K rows")]
    public async Task<List<Product>> Dapper_Select10KAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(Query10K, cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - 10K rows")]
    public async Task<List<Product>> EfCore_Select10KAsync()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().Take(10000).ToListAsync(CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql ReadAllSync - 100K rows")]
    public List<Product> ValueSql_SelectAllSync()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query100K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductMapper);
        return mapper.ReadAllSync(reader, 100000);
    }

    [Benchmark(Description = "ValueSql ReadAllAsync - 100K rows")]
    public async ValueTask<List<Product>> ValueSql_SelectAllAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);
        await using var command = connection.CreateCommand();
        command.CommandText = Query100K;
        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 100000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql Struct Sync - 100K rows")]
    public List<ProductStruct> ValueSql_SelectAllStructSync()
    {
        using var connection = new SqlConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = Query100K;
        using var reader = command.ExecuteReader(FastBehavior);
        var mapper = default(ProductStructMapper);
        return mapper.ReadAllSync(reader, 100000);
    }

    [Benchmark(Description = "Dapper - 100K rows")]
    public async Task<List<Product>> Dapper_SelectAllAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(Query100K, cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - 100K rows")]
    public async Task<List<Product>> EfCore_SelectAllAsync()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products.AsNoTracking().ToListAsync(CancellationToken).ConfigureAwait(false);
    }
}
