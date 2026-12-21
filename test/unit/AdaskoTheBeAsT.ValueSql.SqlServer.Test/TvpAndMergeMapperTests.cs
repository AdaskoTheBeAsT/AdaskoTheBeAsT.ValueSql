using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class TvpAndMergeMapperTests
{
    [Fact]
    public void TvpOrderItemMapper_ShouldExposeExpectedSqlTypeAndMetaData()
    {
        var mapper = default(TvpOrderItemTvpMapper);

        mapper.SqlTypeName.Should().Be("dbo.OrderItemType");

        var meta = mapper.GetMetaData();
        meta.Should().HaveCount(11);
        meta[0].SqlDbType.Should().Be(SqlDbType.Int);
        meta[1].SqlDbType.Should().Be(SqlDbType.NVarChar);
        meta[1].MaxLength.Should().Be(100);
        meta[3].SqlDbType.Should().Be(SqlDbType.Decimal);
        meta[3].Precision.Should().Be(18);
        meta[3].Scale.Should().Be(4);
        meta[5].SqlDbType.Should().Be(SqlDbType.Int);
        meta[6].SqlDbType.Should().Be(SqlDbType.NChar);
        meta[6].MaxLength.Should().Be(1);
        meta[7].SqlDbType.Should().Be(SqlDbType.SmallInt);
        meta[8].SqlDbType.Should().Be(SqlDbType.VarBinary);
        meta[9].SqlDbType.Should().Be(SqlDbType.Date);
        meta[10].SqlDbType.Should().Be(SqlDbType.Time);
    }

    [Fact]
    public void TvpOrderItemMapper_ToSqlDataRecords_ShouldPopulateRecordsAcrossCollectionTypes()
    {
        var mapper = default(TvpOrderItemTvpMapper);
        var items = CreateSampleOrders();

        AssertRecords(mapper.ToSqlDataRecords(items));
        AssertRecords(mapper.ToSqlDataRecords(items.ToArray()));
        AssertRecords(mapper.ToSqlDataRecords(items.Select(static x => x)));
    }

    [Fact]
    public void TvpOrderItemMapper_ToDataReader_ShouldStreamTypedValuesAndHandleNulls()
    {
        var mapper = default(TvpOrderItemTvpMapper);
        var items = CreateSampleOrders();

        using var reader = mapper.ToDataReader(items);
        reader.FieldCount.Should().Be(11);
        reader.GetOrdinal("name").Should().Be(1);
        reader.GetOrdinal("ORDERDATE").Should().Be(9);
        reader.GetOrdinal("MissingColumn").Should().Be(-1);

        reader.Read().Should().BeTrue();
        reader.GetInt32(0).Should().Be(1);
        reader.GetString(1).Should().Be("Order-1");
        reader.IsDBNull(2).Should().BeFalse();
        reader.GetString(2).Should().Be("First");
        reader.GetDecimal(3).Should().Be(12.3400m);
        reader.GetInt32(5).Should().Be((int)WideStatus.Active);
        reader.GetString(6).Should().Be("A");
        reader.GetInt16(7).Should().Be(-5);

        var chars = new char[5];
        reader.GetChars(1, 0, chars, 0, 5).Should().Be(5);
        new string(chars).Should().Be("Order");

        var bytes = new byte[3];
        reader.GetBytes(8, 0, bytes, 0, 3).Should().Be(3);
        bytes.Should().Equal(1, 2, 3);

        reader.Read().Should().BeTrue();
        reader.IsDBNull(2).Should().BeTrue();
        reader.GetValue(2).Should().Be(DBNull.Value);
        reader.IsDBNull(8).Should().BeTrue();
        reader.GetValue(8).Should().Be(DBNull.Value);

        reader.Read().Should().BeFalse();
    }

    [Fact]
    public void TvpStructItemMapper_ShouldWorkForReadOnlyRecordStruct()
    {
        var mapper = default(TvpStructItemTvpMapper);
        mapper.SqlTypeName.Should().Be("dbo.StructItemType");

        var meta = mapper.GetMetaData();
        meta.Should().HaveCount(3);
        meta[1].Name.Should().Be("ItemCode");
        meta[1].MaxLength.Should().Be(50);

        var list = new List<TvpStructItem>
        {
            new(1, "SKU-1", 2.5),
            new(2, "SKU-2", 4.0),
        };

        var seen = new List<(int Id, string Code, double Qty)>();
        foreach (var record in mapper.ToSqlDataRecords(list))
        {
            seen.Add((record.GetInt32(0), record.GetString(1), record.GetDouble(2)));
        }

        seen.Should().Equal((1, "SKU-1", 2.5), (2, "SKU-2", 4.0));
    }

    [Fact]
    public void TvpValidator_ShouldExposeExpectedColumnsAndHash()
    {
        TvpOrderItemTvpValidator.ExpectedColumns.Should().HaveCount(11);
        TvpOrderItemTvpValidator.ExpectedHash.Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task MergeExtensions_ShouldGenerateValidSql_AndShortCircuitAsyncWhenEmpty()
    {
        TvpOrderItemMergeExtensions.MergeSql.Should().Contain("MERGE INTO dbo.Orders AS t");
        TvpOrderItemMergeExtensions.MergeSql.Should().Contain("USING @Items AS s");
        TvpOrderItemMergeExtensions.MergeSql.Should().Contain("ON t.Id = s.Id");
        TvpOrderItemMergeExtensions.MergeSql.Should().Contain("OUTPUT $action AS MergeAction, INSERTED.*");

        await using var connection = new SqlConnection();
        var asyncResults = await connection.MergeWithOutputAsync(
            Array.Empty<TvpOrderItem>(),
            ct: TestContext.Current.CancellationToken);
        asyncResults.Should().BeEmpty();
    }

    [Fact]
    public void MergeExtensions_ShouldShortCircuitSyncWhenEmpty()
    {
        using var connection = new SqlConnection();
        var syncResults = connection.MergeWithOutput(Array.Empty<TvpOrderItem>());
        syncResults.Should().BeEmpty();
    }

    private static List<TvpOrderItem> CreateSampleOrders() =>
    [
        new()
        {
            Id = 1,
            Name = "Order-1",
            Description = "First",
            Amount = 12.3400m,
            CreatedAt = new DateTime(2025, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            Status = WideStatus.Active,
            Grade = 'A',
            Priority = -5,
            Payload = [1, 2, 3],
            OrderDate = new DateOnly(2025, 1, 2),
            OrderTime = new TimeOnly(3, 4, 5),
        },
        new()
        {
            Id = 2,
            Name = "Order-2",
            Description = null,
            Amount = 99.0000m,
            CreatedAt = new DateTime(2025, 2, 3, 4, 5, 6, DateTimeKind.Utc),
            Status = WideStatus.Closed,
            Grade = 'B',
            Priority = 10,
            Payload = null,
            OrderDate = new DateOnly(2025, 2, 3),
            OrderTime = new TimeOnly(4, 5, 6),
        },
    ];

    private static void AssertRecords(IEnumerable<Microsoft.Data.SqlClient.Server.SqlDataRecord> records)
    {
        var materialized = new List<(int Id, string Name, bool DescNull, short Priority, DateTime OrderDate)>();
        foreach (var rec in records)
        {
            materialized.Add((
                rec.GetInt32(0),
                rec.GetString(1),
                rec.IsDBNull(2),
                rec.GetInt16(7),
                rec.GetDateTime(9)));
        }

        materialized.Should().HaveCount(2);
        materialized[0].Should().Be((1, "Order-1", false, (short)-5, new DateTime(2025, 1, 2, 0, 0, 0, DateTimeKind.Unspecified)));
        materialized[1].Should().Be((2, "Order-2", true, (short)10, new DateTime(2025, 2, 3, 0, 0, 0, DateTimeKind.Unspecified)));
    }
}
