using System.Threading;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

public sealed class SqlServerContainerFixture : IAsyncLifetime
{
    public const int SeededRowCount = 5;

    private const string SeedSql =
        "IF OBJECT_ID('dbo.Person', 'U') IS NOT NULL DROP TABLE dbo.Person;" +
        "CREATE TABLE dbo.Person (" +
        " Id INT NOT NULL," +
        " Name NVARCHAR(100) NOT NULL," +
        " Nickname NVARCHAR(100) NULL," +
        " Grade NCHAR(1) NOT NULL," +
        " Flag NCHAR(1) NULL," +
        " Score DECIMAL(18,4) NOT NULL," +
        " Ratio FLOAT NOT NULL," +
        " Ticks BIGINT NOT NULL," +
        " IsActive BIT NOT NULL," +
        " CreatedAt DATETIME2 NOT NULL," +
        " ExternalId UNIQUEIDENTIFIER NOT NULL);" +
        "INSERT INTO dbo.Person (Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId) VALUES" +
        " (1, N'Alice', N'Ali', N'A', N'X', 95.5000, 1.5, 1000, 1, '2024-01-01T08:30:00', '11111111-1111-1111-1111-111111111111')," +
        " (2, N'Bob', NULL, N'B', NULL, 80.0000, 2.5, 2000, 0, '2024-02-02T09:00:00', '22222222-2222-2222-2222-222222222222')," +
        " (3, N'Cara', N'Cee', N'C', N'Z', 70.2500, 3.5, 3000, 1, '2024-03-03T10:15:00', '33333333-3333-3333-3333-333333333333')," +
        " (4, N'Dan', NULL, N'D', N'Q', 60.0000, 4.5, 4000, 0, '2024-04-04T11:45:00', '44444444-4444-4444-4444-444444444444')," +
        " (5, N'Eve', N'Evie', N'E', NULL, 55.7500, 5.5, 5000, 1, '2024-05-05T12:00:00', '55555555-5555-5555-5555-555555555555');" +
        "IF OBJECT_ID('dbo.NullableSample', 'U') IS NOT NULL DROP TABLE dbo.NullableSample;" +
        "CREATE TABLE dbo.NullableSample (" +
        " Id INT NOT NULL," +
        " BoolVal BIT NULL," +
        " ByteVal TINYINT NULL," +
        " ShortVal SMALLINT NULL," +
        " IntVal INT NULL," +
        " LongVal BIGINT NULL," +
        " FloatVal REAL NULL," +
        " DoubleVal FLOAT NULL," +
        " MoneyVal MONEY NULL," +
        " DecimalVal DECIMAL(18,4) NULL," +
        " GuidVal UNIQUEIDENTIFIER NULL," +
        " StringVal NVARCHAR(100) NULL," +
        " CharVal NCHAR(1) NULL," +
        " DateTimeVal DATETIME2 NULL," +
        " DateTimeOffsetVal DATETIMEOFFSET NULL," +
        " TimeSpanVal TIME NULL," +
        " BinaryVal VARBINARY(MAX) NULL);" +
        "INSERT INTO dbo.NullableSample VALUES" +
        " (1, 1, 7, -123, 456789, 9876543210, 1.25, 3.5, 19.99, 1234.5678, 'aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee', N'Hello', N'Z', '2025-03-15T14:30:00', '2025-03-15T14:30:00+02:00', '09:15:30', 0xDEADBEEF)," +
        " (2, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL, NULL);" +
        "IF OBJECT_ID('dbo.CatalogItem', 'U') IS NOT NULL DROP TABLE dbo.CatalogItem;" +
        "CREATE TABLE dbo.CatalogItem (Id INT NOT NULL, Name NVARCHAR(100) NOT NULL, Category NVARCHAR(100) NOT NULL, Region NVARCHAR(50) NULL);" +
        "INSERT INTO dbo.CatalogItem VALUES" +
        " (1, N'Laptop', N'Electronics', N'EU')," +
        " (2, N'Phone', N'Electronics', N'EU')," +
        " (3, N'Tablet', N'Electronics', NULL)," +
        " (4, N'Novel', N'Books', N'US');" +
        "IF OBJECT_ID('dbo.Inventory', 'U') IS NOT NULL DROP TABLE dbo.Inventory;" +
        "CREATE TABLE dbo.Inventory (Id INT NOT NULL PRIMARY KEY, Sku NVARCHAR(100) NOT NULL, Quantity INT NOT NULL, UnitPrice DECIMAL(18,4) NOT NULL);" +
        "IF TYPE_ID('dbo.InventoryItemType') IS NOT NULL DROP TYPE dbo.InventoryItemType;" +
        "CREATE TYPE dbo.InventoryItemType AS TABLE (Id INT NOT NULL, Sku NVARCHAR(100) NOT NULL, Quantity INT NOT NULL, UnitPrice DECIMAL(18,4) NOT NULL);";

    private const string SqlServerImage = "mcr.microsoft.com/mssql/server:2025-latest";

    private readonly MsSqlContainer _container = new MsSqlBuilder(SqlServerImage).Build();

    public string ConnectionString => _container.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await _container.StartAsync(ct);
        await SeedAsync(ct);
    }

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    private async Task SeedAsync(CancellationToken ct)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(ct);

        await using var command = connection.CreateCommand();
        command.CommandText = SeedSql;
        await command.ExecuteNonQueryAsync(ct);
    }
}
