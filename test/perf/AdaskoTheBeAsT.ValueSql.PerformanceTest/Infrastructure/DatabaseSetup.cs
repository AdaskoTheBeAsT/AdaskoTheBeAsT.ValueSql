using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Testcontainers.MsSql;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;

public sealed class DatabaseSetup : IAsyncDisposable
{
    public const string ConnectionStringEnvVar = "VALUESQL_BENCH_CONNSTR";
    private const int RecordCount = 100_000;

    private const string WriteAndLobSchemaSql =
        """
        CREATE TYPE dbo.ProductType AS TABLE (
            Id INT NOT NULL,
            Name NVARCHAR(200) NOT NULL,
            Description NVARCHAR(1000) NULL,
            Price DECIMAL(18,2) NOT NULL,
            Quantity INT NOT NULL,
            Category NVARCHAR(100) NOT NULL,
            IsActive BIT NOT NULL,
            CreatedAt DATETIME2 NOT NULL,
            ModifiedAt DATETIME2 NULL,
            ExternalId UNIQUEIDENTIFIER NOT NULL);

        CREATE TABLE dbo.BulkTarget (
            Id INT NOT NULL,
            Name NVARCHAR(200) NOT NULL,
            Description NVARCHAR(1000) NULL,
            Price DECIMAL(18,2) NOT NULL,
            Quantity INT NOT NULL,
            Category NVARCHAR(100) NOT NULL,
            IsActive BIT NOT NULL,
            CreatedAt DATETIME2 NOT NULL,
            ModifiedAt DATETIME2 NULL,
            ExternalId UNIQUEIDENTIFIER NOT NULL);

        SELECT value AS Id, CAST(REPLICATE(CAST('A' AS VARCHAR(MAX)), 4096) AS VARBINARY(MAX)) AS Content
        INTO dbo.SmallBlob
        FROM GENERATE_SERIES(1, 200);

        SELECT value AS Id, CAST(REPLICATE(CAST('A' AS VARCHAR(MAX)), 204800) AS VARBINARY(MAX)) AS Content
        INTO dbo.LargeBlob
        FROM GENERATE_SERIES(1, 20);

        SELECT REPLICATE(CAST(N'A' AS NVARCHAR(MAX)), 2621440) AS Content
        INTO dbo.LargeText;
        """;

    private readonly MsSqlContainer? _container;

    public DatabaseSetup(bool allowExternalEnv = true)
    {
        if (allowExternalEnv)
        {
            var existing = Environment.GetEnvironmentVariable(ConnectionStringEnvVar);
            if (!string.IsNullOrWhiteSpace(existing))
            {
                ConnectionString = existing;
                return;
            }
        }

        _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest")
            .Build();
    }

    public string ConnectionString { get; private set; } = string.Empty;

    public bool OwnsContainer => _container is not null;

    public async Task InitializeAsync()
    {
        if (_container is null)
        {
            return;
        }

        await _container.StartAsync().ConfigureAwait(false);
        ConnectionString = _container.GetConnectionString();

        await CreateSchemaAsync().ConfigureAwait(false);
        await SeedDataAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return _container is not null ? _container.DisposeAsync() : ValueTask.CompletedTask;
    }

    private async Task CreateSchemaAsync()
    {
        var options = new DbContextOptionsBuilder<ProductDbContext>()
            .UseSqlServer(ConnectionString)
            .Options;

        await using var context = new ProductDbContext(options);
        await context.Database.EnsureCreatedAsync().ConfigureAwait(false);
        await context.Database.ExecuteSqlRawAsync(WriteAndLobSchemaSql).ConfigureAwait(false);
    }

    private async Task SeedDataAsync()
    {
        Console.WriteLine($"Seeding {RecordCount:N0} records via SqlBulkCopy + ProductTvpMapper...");

        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync().ConfigureAwait(false);

        var categories = new[]
        {
            "Electronics", "Clothing", "Food", "Books", "Sports",
            "Home", "Garden", "Toys", "Health", "Beauty",
        };
#pragma warning disable S2245 // Deterministic seed for reproducible benchmark data; not security-sensitive
        var random = new Random(42);
#pragma warning restore S2245
        var now = DateTime.UtcNow;
        var items = new List<Product>(RecordCount);

        for (var i = 0; i < RecordCount; i++)
        {
            var category = categories[random.Next(categories.Length)];
            var hasDescription = random.Next(10) > 2;
            var hasModifiedAt = random.Next(10) > 5;

            items.Add(new Product
            {
                Id = i + 1,
                Name = $"Product {i}",
                Description = hasDescription ? $"Description for product {i}" : null,
                Price = Math.Round((decimal)(random.NextDouble() * 1000), 2),
                Quantity = random.Next(0, 10000),
                Category = category,
                IsActive = random.Next(10) > 1,
                CreatedAt = now.AddDays(-random.Next(0, 365)),
                ModifiedAt = hasModifiedAt ? now.AddDays(-random.Next(0, 30)) : null,
                ExternalId = Guid.NewGuid(),
            });
        }

        var tvpMapper = default(ProductTvpMapper);
        using var dataReader = tvpMapper.ToDataReader(items);
        using var bulkCopy = new SqlBulkCopy(connection, SqlBulkCopyOptions.KeepIdentity, null)
        {
            DestinationTableName = "dbo.Products",
            BatchSize = 10_000,
            BulkCopyTimeout = 120,
        };

        await bulkCopy.WriteToServerAsync(dataReader).ConfigureAwait(false);
        Console.WriteLine($"Seeding complete. Total records: {RecordCount:N0}");
    }
}
