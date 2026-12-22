using System;
using System.Buffers;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlTypes;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class BinaryColumnIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string SelectValue = "SELECT CAST(0xDEADBEEF AS VARBINARY(MAX))";
    private const string SelectNull = "SELECT CAST(NULL AS VARBINARY(MAX))";
    private const string SelectEmpty = "SELECT CAST(0x AS VARBINARY(MAX))";
    private const string SelectNotBinary = "SELECT CAST(1 AS INT)";

    private const int LargeBlobLength = 200_000;
    private const string SelectLarge =
        "SELECT CAST(REPLICATE(CAST('A' AS VARCHAR(MAX)), 200000) AS VARBINARY(MAX))";

    private static readonly byte[] ExpectedValue = [0xDE, 0xAD, 0xBE, 0xEF];

    private readonly SqlServerContainerFixture _fixture = fixture;

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public void GetBinaryAsStream_ShouldReturnRewoundContent(CommandBehavior behavior)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectValue);
        using var reader = ReadFirstRow(command, behavior);

        using var stream = ValueSqlBulkReader.ReadBinaryColumn(reader, 0);

        stream.Position.Should().Be(0);
        stream.ToArray().Should().Equal(ExpectedValue);
    }

    [Theory]
    [InlineData(SelectNull)]
    [InlineData(SelectEmpty)]
    public void GetBinaryAsStream_ShouldReturnEmptyStream_WhenThereIsNoContent(string sql)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, sql);
        using var reader = ReadFirstRow(command, CommandBehavior.Default);

        using var stream = reader.GetBinaryAsStream(0);

        stream.Length.Should().Be(0);
    }

    [Fact]
    public void GetBinaryAsStreamOrNull_ShouldReturnNull_OnlyForDbNull()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectNull);
        using (var reader = ReadFirstRow(command, CommandBehavior.Default))
        {
            using var stream = reader.GetBinaryAsStreamOrNull(0);
            stream.Should().BeNull();
        }

        command.CommandText = SelectEmpty;
        using (var reader = ReadFirstRow(command, CommandBehavior.Default))
        {
            using var stream = reader.GetBinaryAsStreamOrNull(0);
            stream.Should().NotBeNull();
        }
    }

    [Theory]
    [InlineData(SelectValue, 4)]
    [InlineData(SelectNull, 0)]
    [InlineData(SelectEmpty, 0)]
    [InlineData(SelectLarge, LargeBlobLength)]
    public async Task GetBinaryAsStreamAsync_ShouldReturnWholeContentAsync(string sql, int expectedLength)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100, SCS0002 // The SQL comes from constants declared in this class
        command.CommandText = sql;
#pragma warning restore CA2100, SCS0002
        await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SequentialAccess, ct);
        (await reader.ReadAsync(ct)).Should().BeTrue();

        await using var stream = await reader.GetBinaryAsStreamAsync(0, ct);

        stream.Position.Should().Be(0);
        stream.Length.Should().Be(expectedLength);
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public void LargeBlob_ShouldBeReadCompletely_ByEverySyncApi(CommandBehavior behavior)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectLarge);
        var expected = Enumerable.Repeat((byte)'A', LargeBlobLength).ToArray();

        using (var reader = ReadFirstRow(command, behavior))
        {
            using var stream = reader.GetBinaryAsStream(0);
            stream.ToArray().AsSpan().SequenceEqual(expected).Should().BeTrue();
        }

        using (var reader = ReadFirstRow(command, behavior))
        {
            using var rented = reader.GetBinaryAsRentedBytes(0);
            rented.ToArray().AsSpan().SequenceEqual(expected).Should().BeTrue();
        }

        using (var reader = ReadFirstRow(command, behavior))
        {
            var (array, length) = reader.GetBinaryAsRentedArray(0);
            try
            {
                array.AsSpan(0, length).SequenceEqual(expected).Should().BeTrue();
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(array);
            }
        }
    }

    [Theory]
    [InlineData(SelectNull)]
    [InlineData(SelectEmpty)]
    public void RentedReads_ShouldReturnNothingToRelease_WhenThereIsNoContent(string sql)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, sql);
        using var reader = ReadFirstRow(command, CommandBehavior.Default);

        using var rented = reader.GetBinaryAsRentedBytes(0);
        var (array, length) = reader.GetBinaryAsRentedArray(0);

        rented.IsEmpty.Should().BeTrue();
        array.Should().BeEmpty();
        length.Should().Be(0);
    }

    [Fact]
    public void GetBinaryStream_ShouldReadFromReader_OrReturnNull()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectValue);
        using (var reader = ReadFirstRow(command, CommandBehavior.SequentialAccess))
        {
            using var source = reader.GetBinaryStream(0);
            source.Should().NotBeNull();
            using var copy = new MemoryStream();
            source.CopyTo(copy);
            copy.ToArray().Should().Equal(ExpectedValue);
        }

        command.CommandText = SelectNull;
        using (var reader = ReadFirstRow(command, CommandBehavior.SequentialAccess))
        {
            using var source = reader.GetBinaryStream(0);
            source.Should().BeNull();
        }
    }

    [Fact]
    public async Task StreamReads_ShouldPropagateError_WhenColumnIsNotBinaryAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectNotBinary;
        await using var reader = await command.ExecuteReaderAsync(ct);
        (await reader.ReadAsync(ct)).Should().BeTrue();

#pragma warning disable AccessToDisposedClosure // The delegates run before the reader is disposed
        var readSync = () => reader.GetBinaryAsStream(0);
        var readAsync = async () => await reader.GetBinaryAsStreamAsync(0, ct);
#pragma warning restore AccessToDisposedClosure

        readSync.Should().Throw<InvalidCastException>();
        await readAsync.Should().ThrowAsync<InvalidCastException>();
    }

    [Theory]
    [InlineData("CAST(0x00000000DEADBEEF AS ROWVERSION)", "00000000DEADBEEF")]
    [InlineData("CAST(0xDEADBEEF AS BINARY(6))", "DEADBEEF0000")]
    [InlineData("CAST(0xDEADBEEF AS IMAGE)", "DEADBEEF")]
    [InlineData("CAST(CAST(0xDEADBEEF AS VARBINARY(4)) AS SQL_VARIANT)", "DEADBEEF")]
    [InlineData("CAST(0x AS VARBINARY(8))", "")]
    public void GetBytesFast_ShouldReadEveryBinaryColumnType(string column, string expectedHex)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, $"SELECT {column}, {column}");
        foreach (var behavior in new[] { CommandBehavior.Default, CommandBehavior.SequentialAccess })
        {
            using var reader = ReadFirstRow(command, behavior);

            Convert.ToHexString(reader.GetBytesFast(0)).Should().Be(expectedHex);
            Convert.ToHexString(reader.GetNullableBytes(1)!).Should().Be(expectedHex);
        }
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public void GetBytesFast_ShouldReturnIndependentArrays_ForEveryRow(CommandBehavior behavior)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(
            connection,
            "SELECT Content FROM (VALUES (1, 0x0101), (2, 0x0202), (3, 0x0303)) AS Rows(Id, Content) ORDER BY Id");
        using var reader = command.ExecuteReader(behavior);
        var rows = new List<byte[]>();

        while (reader.Read())
        {
            var content = reader.GetBytesFast(0);
            rows.ForEach(static previous => previous.AsSpan().Clear());
            rows.Add(content);
        }

        rows.Should().HaveCount(3);
        rows[0].Should().Equal(0, 0);
        rows[1].Should().Equal(0, 0);
        rows[2].Should().Equal(3, 3);
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public void GetBytesFast_ShouldThrow_ForDbNull(CommandBehavior behavior)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectNull);
        using var reader = ReadFirstRow(command, behavior);

#pragma warning disable AccessToDisposedClosure // The delegate runs before the reader is disposed
        var read = () => reader.GetBytesFast(0);
#pragma warning restore AccessToDisposedClosure

        read.Should().Throw<SqlNullValueException>();
    }

    [Theory]
    [InlineData(CommandBehavior.Default, 1)]
    [InlineData(CommandBehavior.SequentialAccess, 1)]
    public void GetBytesFast_ShouldAllocateTheValueOnce(CommandBehavior behavior, int expectedCopies)
        => MeasureCopies(behavior, static reader => reader.GetBytesFast(0).Length).Should().Be(expectedCopies);

    [Theory]
    [InlineData(CommandBehavior.Default, 1)]
    [InlineData(CommandBehavior.SequentialAccess, 0)]
    public void RentedAndStreamReads_ShouldNotCopyTheValueAgain(CommandBehavior behavior, int expectedCopies)
    {
        MeasureCopies(
            behavior,
            static reader =>
            {
                using var rented = reader.GetBinaryAsRentedBytes(0);
                return rented.Length;
            }).Should().Be(expectedCopies);

        MeasureCopies(
            behavior,
            static reader =>
            {
                var (array, length) = reader.GetBinaryAsRentedArray(0);
                ArrayPool<byte>.Shared.Return(array);
                return length;
            }).Should().Be(expectedCopies);

        MeasureCopies(
            behavior,
            static reader =>
            {
                using var stream = reader.GetBinaryAsStream(0);
                return (int)stream.Length;
            }).Should().Be(expectedCopies);
    }

    [Fact]
    public void SequentialStreamRead_ShouldReturnEveryBlockToThePool()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectLarge);
        using var reader = ReadFirstRow(command, CommandBehavior.SequentialAccess);
        var inUse = BinaryBufferPool.SharedManager.SmallPoolInUseSize;

        using (var stream = reader.GetBinaryAsStream(0))
        {
            stream.Length.Should().Be(LargeBlobLength);
        }

        BinaryBufferPool.SharedManager.SmallPoolInUseSize.Should().Be(inUse);
    }

    [Fact]
    public async Task SequentialStreamRead_ShouldReturnEveryBlockToThePoolAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = OpenConnection();
        await using var command = CreateCommand(connection, SelectLarge);
        await using var reader = ReadFirstRow(command, CommandBehavior.SequentialAccess);
        var inUse = BinaryBufferPool.SharedManager.SmallPoolInUseSize;

        await using (var stream = await reader.GetBinaryAsStreamAsync(0, ct))
        {
            stream.Length.Should().Be(LargeBlobLength);
        }

        BinaryBufferPool.SharedManager.SmallPoolInUseSize.Should().Be(inUse);
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public void RentedReads_ShouldStillReadTextColumnsAsBytes(CommandBehavior behavior)
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, "SELECT CAST(N'AB' AS NVARCHAR(MAX))");

        using (var reader = ReadFirstRow(command, behavior))
        {
            using var rented = reader.GetBinaryAsRentedBytes(0);
            rented.ToArray().Should().Equal((byte)'A', 0, (byte)'B', 0);
        }

        using (var reader = ReadFirstRow(command, behavior))
        {
            var (array, length) = reader.GetBinaryAsRentedArray(0);
            array.AsSpan(0, length).ToArray().Should().Equal((byte)'A', 0, (byte)'B', 0);
            ArrayPool<byte>.Shared.Return(array);
        }
    }

    [Fact]
    public void RentedBytes_ShouldLeaveTheBufferedRowIntact_WhenDisposedTwice()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectValue);
        using var reader = ReadFirstRow(command, CommandBehavior.Default);

        var rented = reader.GetBinaryAsRentedBytes(0);
#pragma warning disable IDISP016, IDISP017 // Disposing twice is what this test checks
        rented.Dispose();
        rented.Dispose();
#pragma warning restore IDISP016, IDISP017
        var other = ArrayPool<byte>.Shared.Rent(ExpectedValue.Length);
        other.AsSpan().Fill(0xFF);

        rented.IsEmpty.Should().BeTrue();
        reader.GetBytesFast(0).Should().Equal(ExpectedValue);
        ArrayPool<byte>.Shared.Return(other);
    }

    [Fact]
    public void ScalarHelpers_ShouldReadValuesAndNulls()
    {
        using var connection = OpenConnection();
        using var command = CreateCommand(
            connection,
            "SELECT BinaryVal, TimeSpanVal, IntVal FROM dbo.NullableSample ORDER BY Id");
        using var reader = command.ExecuteReader();

        reader.Read().Should().BeTrue();
        reader.IsDBNullFast(0).Should().BeFalse();
        reader.GetBytesFast(0).Should().Equal(ExpectedValue);
        reader.GetNullableTimeSpan(1).Should().Be(new TimeSpan(9, 15, 30));
        reader.GetNullableValue<int>(2).Should().Be(456789);

        reader.Read().Should().BeTrue();
        reader.IsDBNullFast(0).Should().BeTrue();
        reader.GetNullableTimeSpan(1).Should().BeNull();
        reader.GetNullableValue<int>(2).Should().BeNull();
    }

    private static SqlCommand CreateCommand(SqlConnection connection, string sql)
    {
        var command = connection.CreateCommand();
#pragma warning disable CA2100, SCS0002 // The SQL comes from constants declared in this class
        command.CommandText = sql;
#pragma warning restore CA2100, SCS0002
        return command;
    }

    private static SqlDataReader ReadFirstRow(SqlCommand command, CommandBehavior behavior)
    {
        var reader = command.ExecuteReader(behavior);
        reader.Read().Should().BeTrue();
        return reader;
    }

    // How many times the bytes of the large value were allocated while reading it, rounded down.
    private long MeasureCopies(CommandBehavior behavior, Func<SqlDataReader, int> read)
    {
        ArgumentNullException.ThrowIfNull(read);

        using var connection = OpenConnection();
        using var command = CreateCommand(connection, SelectLarge);
        var allocated = 0L;

        // The first pass fills the pools and compiles the code.
        for (var pass = 0; pass < 2; pass++)
        {
            using var reader = ReadFirstRow(command, behavior);
            var before = GC.GetAllocatedBytesForCurrentThread();
            var length = read(reader);
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            length.Should().Be(LargeBlobLength);
        }

        return allocated / LargeBlobLength;
    }

    private SqlConnection OpenConnection()
    {
        var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        return connection;
    }
}
