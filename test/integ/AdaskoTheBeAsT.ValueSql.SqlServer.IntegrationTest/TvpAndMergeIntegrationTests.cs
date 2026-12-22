using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class TvpAndMergeIntegrationTests(SqlServerContainerFixture fixture)
{
    private readonly SqlServerContainerFixture _fixture = fixture;

    [Fact]
    public async Task TvpValidator_ShouldConfirmTvpExistsAndMatchesSchemaAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);

        var exists = await InventoryItemTvpValidator.ExistsAsync(connection, ct);
        exists.Should().BeTrue();

        var (valExists, isValid, error) = await InventoryItemTvpValidator.ValidateAsync(connection, ct);
        valExists.Should().BeTrue();
        isValid.Should().BeTrue();
        error.Should().BeNull();
    }

    [Fact]
    public async Task MergeWithOutputAsync_ShouldInsertAndUpdateRowsAndMapOutputEntitiesAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);

        await using (var cleanup = connection.CreateCommand())
        {
            cleanup.CommandText = "TRUNCATE TABLE dbo.Inventory;";
            await cleanup.ExecuteNonQueryAsync(ct);
        }

        var initialBatch = new List<InventoryItem>
        {
            new() { Id = 1, Sku = "SKU-100", Quantity = 10, UnitPrice = 25.5000m },
            new() { Id = 2, Sku = "SKU-200", Quantity = 20, UnitPrice = 49.9900m },
        };

        var inserted = await connection.MergeWithOutputAsync(initialBatch, ct: ct);
        inserted.Should().HaveCount(2);
        inserted[0].Action.Should().Be("INSERT");
        inserted[0].Item.Sku.Should().Be("SKU-100");
        inserted[1].Action.Should().Be("INSERT");
        inserted[1].Item.Quantity.Should().Be(20);

        var upsertBatch = new List<InventoryItem>
        {
            new() { Id = 2, Sku = "SKU-200", Quantity = 99, UnitPrice = 44.0000m },
            new() { Id = 3, Sku = "SKU-300", Quantity = 5, UnitPrice = 10.0000m },
        };

        var upserted = await connection.MergeWithOutputAsync(upsertBatch, ct: ct);
        upserted.Should().HaveCount(2);
        upserted.Should().Contain(x => x.Action == "UPDATE" && x.Item.Id == 2 && x.Item.Quantity == 99 && x.Item.UnitPrice == 44.0000m);
        upserted.Should().Contain(x => x.Action == "INSERT" && x.Item.Id == 3 && x.Item.Sku == "SKU-300");
    }

    [Fact]
    public async Task TvpDataReader_ShouldStreamRowsDirectlyIntoSqlServerAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);

        var mapper = default(InventoryItemTvpMapper);
        var items = new[]
        {
            new InventoryItem { Id = 10, Sku = "DR-1", Quantity = 3, UnitPrice = 7.2500m },
            new InventoryItem { Id = 11, Sku = "DR-2", Quantity = 8, UnitPrice = 14.5000m },
        };

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT Id, Sku, Quantity, UnitPrice FROM @Items ORDER BY Id";
        using var tvpReader = mapper.ToDataReader(items);
        var param = new SqlParameter("@Items", SqlDbType.Structured)
        {
            TypeName = mapper.SqlTypeName,
            Value = tvpReader,
        };
        cmd.Parameters.Add(param);

        await using var reader = await cmd.ExecuteReaderAsync(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct);
        var entityMapper = default(InventoryItemMapper);
        var echoed = await entityMapper.ReadAllAsync(reader, cancellationToken: ct);

        echoed.Should().HaveCount(2);
        echoed[0].Id.Should().Be(10);
        echoed[0].Sku.Should().Be("DR-1");
        echoed[1].Id.Should().Be(11);
        echoed[1].UnitPrice.Should().Be(14.5000m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(250)]
    public async Task AddTableValuedParameter_ShouldSendEveryRow_FromCollectionsAndLazyQueriesAsync(int rowCount)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        var query = Enumerable.Range(1, rowCount)
            .Select(static id => new InventoryItem { Id = id, Sku = "SKU-1", Quantity = id * 2, UnitPrice = id + 0.25m });

        foreach (var items in new[] { query, query.ToArray(), query.ToList() })
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT Id, Sku, Quantity, UnitPrice FROM @Items ORDER BY Id";
            command.Parameters.AddTableValuedParameter("@Items", items, default(InventoryItemTvpMapper));

            await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct);
            var echoed = await default(InventoryItemMapper).ReadAllAsync(reader, cancellationToken: ct);

            echoed.Should().BeEquivalentTo(query, static o => o.WithStrictOrdering());
        }
    }

    [Fact]
    public async Task TvpDataReader_ShouldFeedSqlBulkCopy_WithBooleanAndNullColumnsAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE #Flag (Id INT NOT NULL, IsActive BIT NOT NULL, IsArchived BIT NULL);";
        await command.ExecuteNonQueryAsync(ct);
        FlagItem[] items =
        [
            new() { Id = 1, IsActive = true, IsArchived = false },
            new() { Id = 2, IsActive = false, IsArchived = true },
            new() { Id = 3, IsActive = true, IsArchived = null },
        ];

        using (var bulkCopy = new SqlBulkCopy(connection) { DestinationTableName = "#Flag" })
        {
            using var source = default(FlagItemTvpMapper).ToDataReader(items);
            await bulkCopy.WriteToServerAsync(source, ct);
        }

        command.CommandText = "SELECT Id, IsActive, IsArchived FROM #Flag ORDER BY Id";
        await using var reader = await command.ExecuteReaderAsync(ct);
        var copied = await default(FlagItemMapper).ReadAllAsync(reader, cancellationToken: ct);

        copied.Should().BeEquivalentTo(items, static o => o.WithStrictOrdering());
    }
}
