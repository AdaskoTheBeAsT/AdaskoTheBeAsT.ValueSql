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
public class QueryBenchmarks
{
    private const CommandBehavior FastBehavior = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult;
    private const CommandBehavior SingleRowBehavior = CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow;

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

    [Benchmark(Description = "ValueSql - Select All (1000 rows)")]
    public async ValueTask<List<Product>> ValueSql_SelectTop1000Async()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT TOP 1000 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products";

        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductMapper);
        return await mapper.ReadAllAsync(reader, 1000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "Dapper - Select All (1000 rows)")]
    public async Task<List<Product>> Dapper_SelectTop1000Async()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(
            "SELECT TOP 1000 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products",
            cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - Select All (1000 rows)")]
    public async Task<List<Product>> EfCore_SelectTop1000Async()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products
            .AsNoTracking()
            .Take(1000)
            .ToListAsync(CancellationToken)
            .ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql - Select by Category")]
    public async ValueTask<List<ProductDedup>> ValueSql_SelectByCategoryAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products WHERE Category = @Category";
        command.Parameters.Add("@Category", SqlDbType.NVarChar, 100).Value = "Electronics";

        await using var reader = await command.ExecuteReaderAsync(FastBehavior, CancellationToken).ConfigureAwait(false);
        var mapper = default(ProductDedupMapper);
        return await mapper.ReadAllAsync(reader, 10000, CancellationToken).ConfigureAwait(false);
    }

    [Benchmark(Description = "Dapper - Select by Category")]
    public async Task<List<Product>> Dapper_SelectByCategoryAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        var result = await connection.QueryAsync<Product>(new CommandDefinition(
            "SELECT Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products WHERE Category = @Category",
            new { Category = "Electronics" },
            cancellationToken: CancellationToken)).ConfigureAwait(false);
        return [.. result];
    }

    [Benchmark(Description = "EF Core - Select by Category")]
    public async Task<List<Product>> EfCore_SelectByCategoryAsync()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products
            .AsNoTracking()
            .Where(p => p.Category == "Electronics")
            .ToListAsync(CancellationToken)
            .ConfigureAwait(false);
    }

    [Benchmark(Description = "ValueSql - Single Row by Id")]
    public async ValueTask<Product?> ValueSql_SingleByIdAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(CancellationToken).ConfigureAwait(false);

        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT TOP 1 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products WHERE Id = @Id";
        command.Parameters.Add("@Id", SqlDbType.Int).Value = 50000;

        await using var reader = await command.ExecuteReaderAsync(SingleRowBehavior, CancellationToken).ConfigureAwait(false);
        if (await reader.ReadAsync(CancellationToken).ConfigureAwait(false))
        {
            var mapper = default(ProductMapper);
            return mapper.MapFast(reader);
        }

        return null;
    }

    [Benchmark(Description = "Dapper - Single Row by Id")]
    public async Task<Product?> Dapper_SingleByIdAsync()
    {
        await using var connection = new SqlConnection(_connectionString);
        return await connection.QueryFirstOrDefaultAsync<Product>(new CommandDefinition(
            "SELECT TOP 1 Id, Name, Description, Price, Quantity, Category, IsActive, CreatedAt, ModifiedAt, ExternalId FROM Products WHERE Id = @Id",
            new { Id = 50000 },
            cancellationToken: CancellationToken)).ConfigureAwait(false);
    }

    [Benchmark(Description = "EF Core - Single Row by Id")]
    public async Task<Product?> EfCore_SingleByIdAsync()
    {
        await using var context = new ProductDbContext(_dbContextOptions);
        return await context.Products
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == 50000, CancellationToken)
            .ConfigureAwait(false);
    }
}
