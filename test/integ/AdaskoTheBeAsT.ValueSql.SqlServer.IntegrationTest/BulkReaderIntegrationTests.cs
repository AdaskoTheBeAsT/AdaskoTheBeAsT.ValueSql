using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class BulkReaderIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string SelectPersonStructs = "SELECT Id, Name, Nickname, IsActive FROM dbo.Person ORDER BY Id";

    private const string SelectPersonsWithBinary =
        "SELECT p.Id, p.Name, p.Nickname, p.IsActive, n.BinaryVal " +
        "FROM dbo.Person p LEFT JOIN dbo.NullableSample n ON n.Id = p.Id ORDER BY p.Id";

    private const int GeneratedRowCount = 1000;

    private const string SelectGeneratedRows =
        "SELECT TOP (1000) CAST(ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS INT) AS Id, N'Name' AS Name, " +
        "CAST(NULL AS NVARCHAR(100)) AS Nickname, CAST(1 AS BIT) AS IsActive " +
        "FROM sys.all_columns a CROSS JOIN sys.all_columns b ORDER BY Id";

    private static readonly int[] AllPersonIds = [1, 2, 3, 4, 5];

    private readonly SqlServerContainerFixture _fixture = fixture;

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(100)]
    public void ReadAllSync_ShouldReturnExactRows_ForAnyEstimate(int estimatedCount)
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        using var reader = command.ExecuteReader();

        var people = ValueSqlReader.ReadAllSync<PersonStruct, PersonStructMapper>(reader, default, estimatedCount);

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Fact]
    public void ReadAllBufferedSync_ShouldKeepAllRows_WhenListGrowsRepeatedly()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectGeneratedRows;
        using var reader = command.ExecuteReader();

        var rows = ValueSqlBulkReader.ReadAllBufferedSync<PersonStruct, PersonStructMapper>(reader, default, 1);

        rows.Select(static row => row.Id).Should().Equal(Enumerable.Range(1, GeneratedRowCount));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task ReadAllBufferedAsync_ShouldReturnExactRows_ForAnyEstimateAsync(int estimatedCount)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var people = await ValueSqlBulkReader.ReadAllBufferedAsync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            estimatedCount,
            ct);

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Fact]
    public void ReadIntoSync_ShouldFillChunks_AndIgnoreEmptyDestination()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        using var reader = command.ExecuteReader();

        ValueSqlReader.ReadIntoSync(reader, default(PersonStructMapper), Span<PersonStruct>.Empty).Should().Be(0);

        var chunk = new PersonStruct[2];
        var ids = new List<int>();
        int read;
        while ((read = ValueSqlReader.ReadIntoSync(reader, default(PersonStructMapper), chunk.AsSpan())) > 0)
        {
            ids.AddRange(chunk.Take(read).Select(static person => person.Id));
        }

        ids.Should().Equal(AllPersonIds);
    }

    [Fact]
    public async Task ReadIntoAsync_ShouldNotConsumeRows_WhenDestinationIsEmptyAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var destination = new PersonStruct[AllPersonIds.Length];

        var none = await ValueSqlReader.ReadIntoAsync(reader, default(PersonStructMapper), Memory<PersonStruct>.Empty, ct);
        var all = await ValueSqlReader.ReadIntoAsync(reader, default(PersonStructMapper), destination.AsMemory(), ct);

        none.Should().Be(0);
        all.Should().Be(AllPersonIds.Length);
        destination.Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Fact]
    public void ReadIntoBufferSync_ShouldAppendAllRows()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        using var reader = command.ExecuteReader();
        using var buffer = new ArrayBuffer<PersonStruct>(1);

        var added = ValueSqlReader.ReadIntoBufferSync(reader, default(PersonStructMapper), buffer);

        added.Should().Be(AllPersonIds.Length);
        buffer.ToList().Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(5)]
    [InlineData(10)]
    public void ReadAllWithKnownCountSync_ShouldReturnExactRows_WhenHintIsWrong(int expectedCount)
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        using var reader = command.ExecuteReader();

        var people = ValueSqlBulkReader.ReadAllWithKnownCountSync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            expectedCount);

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(10)]
    public async Task ReadAllWithKnownCountAsync_ShouldReturnExactRows_WhenHintIsWrongAsync(int expectedCount)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var people = await ValueSqlBulkReader.ReadAllWithKnownCountAsync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            expectedCount,
            ct);

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
    }

    [Fact]
    public async Task ReadAllWithKnownCount_ShouldRejectNegativeCountAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        await using var reader = await command.ExecuteReaderAsync(ct);

#pragma warning disable AccessToDisposedClosure // The delegates run before the reader is disposed
        var readSync = () => ValueSqlBulkReader.ReadAllWithKnownCountSync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            -1);
        var readAsync = async () => await ValueSqlBulkReader.ReadAllWithKnownCountAsync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            -1,
            ct);
#pragma warning restore AccessToDisposedClosure

        readSync.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("expectedCount");
        await readAsync.Should().ThrowAsync<ArgumentOutOfRangeException>().WithParameterName("expectedCount");
    }

    [Fact]
    public async Task StreamAsync_ShouldYieldRowsInOrderAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonStructs;
        await using var reader = await command.ExecuteReaderAsync(ct);
        var ids = new List<int>();

        await foreach (var person in ValueSqlBulkReader.StreamAsync<PersonStruct, PersonStructMapper>(reader, default, ct))
        {
            ids.Add(person.Id);
        }

        ids.Should().Equal(AllPersonIds);
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public async Task ReadAllWithBinaryAsync_ShouldPairEntitiesWithBinaryDataAsync(CommandBehavior behavior)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectPersonsWithBinary;
        await using var reader = await command.ExecuteReaderAsync(behavior, ct);

        var rows = await ValueSqlBulkReader.ReadAllWithBinaryAsync<PersonStruct, PersonStructMapper>(
            reader,
            default,
            binaryOrdinal: 4,
            cancellationToken: ct);

        try
        {
            rows.Select(static row => row.Entity.Id).Should().Equal(AllPersonIds);
            rows[0].BinaryData.ToArray().Should().Equal(0xDE, 0xAD, 0xBE, 0xEF);
            rows.Skip(1).Should().OnlyContain(static row => row.BinaryData.Length == 0);
        }
        finally
        {
            foreach (var row in rows)
            {
                await row.BinaryData.DisposeAsync();
            }
        }
    }
}
