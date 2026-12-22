using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using AdaskoTheBeAsT.ValueSql.Runtime;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;
using Microsoft.Data.SqlClient;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
public class WriteBenchmarks
{
    private const int RowCount = 1000;
    private const string CountItems = "SELECT COUNT(*) FROM @Items";
    private const string BulkTarget = "dbo.BulkTarget";

    private DatabaseSetup? _setup;
    private string _connectionString = string.Empty;
    private List<Product> _products = [];

    [GlobalSetup]
    public async Task SetupAsync()
    {
        _setup = new DatabaseSetup();
        await _setup.InitializeAsync().ConfigureAwait(false);
        _connectionString = _setup.ConnectionString;
        _products = SampleProducts.Create(RowCount);
    }

    [GlobalCleanup]
    public async Task CleanupAsync()
    {
        if (_setup is not null)
        {
            await _setup.DisposeAsync().ConfigureAwait(false);
        }
    }

    [Benchmark(Description = "TVP AddTableValuedParameter - 1K rows")]
    public int TvpRecords_1K()
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = CountItems;
        command.Parameters.AddTableValuedParameter("@Items", _products, default(ProductTvpMapper));
        return (int)command.ExecuteScalar();
    }

    [Benchmark(Description = "TVP ToDataReader - 1K rows")]
    public int TvpDataReader_1K()
    {
        using var reader = default(ProductTvpMapper).ToDataReader(_products);
        return SendTableValuedParameter(reader);
    }

    [Benchmark(Description = "TVP DataTable - 1K rows")]
    public int TvpDataTable_1K()
    {
        using var table = CreateDataTable(_products);
        return SendTableValuedParameter(table);
    }

    // The bulk copy benchmarks truncate the target table so every run writes to an empty table.
    [Benchmark(Description = "SqlBulkCopy ToDataReader - 1K rows")]
    public void BulkCopyDataReader_1K()
    {
        using var connection = OpenConnection();
        TruncateBulkTarget(connection);
        using var bulkCopy = new SqlBulkCopy(connection) { DestinationTableName = BulkTarget };
        using var reader = default(ProductTvpMapper).ToDataReader(_products);
        bulkCopy.WriteToServer(reader);
    }

    [Benchmark(Description = "SqlBulkCopy DataTable - 1K rows")]
    public void BulkCopyDataTable_1K()
    {
        using var connection = OpenConnection();
        TruncateBulkTarget(connection);
        using var bulkCopy = new SqlBulkCopy(connection) { DestinationTableName = BulkTarget };
        using var table = CreateDataTable(_products);
        bulkCopy.WriteToServer(table);
    }

    private static void TruncateBulkTarget(SqlConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "TRUNCATE TABLE dbo.BulkTarget";
        command.ExecuteNonQuery();
    }

    private static DataTable CreateDataTable(List<Product> products)
    {
        var table = new DataTable();
        table.Columns.Add("Id", typeof(int));
        table.Columns.Add("Name", typeof(string));
        table.Columns.Add("Description", typeof(string));
        table.Columns.Add("Price", typeof(decimal));
        table.Columns.Add("Quantity", typeof(int));
        table.Columns.Add("Category", typeof(string));
        table.Columns.Add("IsActive", typeof(bool));
        table.Columns.Add("CreatedAt", typeof(DateTime));
        table.Columns.Add("ModifiedAt", typeof(DateTime));
        table.Columns.Add("ExternalId", typeof(Guid));
        foreach (var product in products)
        {
            table.Rows.Add(
                product.Id,
                product.Name,
                product.Description,
                product.Price,
                product.Quantity,
                product.Category,
                product.IsActive,
                product.CreatedAt,
                product.ModifiedAt,
                product.ExternalId);
        }

        return table;
    }

    private int SendTableValuedParameter(object value)
    {
        using var connection = OpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = CountItems;
        command.Parameters.Add(
            new SqlParameter("@Items", SqlDbType.Structured)
            {
                TypeName = default(ProductTvpMapper).SqlTypeName,
                Value = value,
            });
        return (int)command.ExecuteScalar();
    }

    private SqlConnection OpenConnection()
    {
        var connection = new SqlConnection(_connectionString);
        connection.Open();
        return connection;
    }
}
