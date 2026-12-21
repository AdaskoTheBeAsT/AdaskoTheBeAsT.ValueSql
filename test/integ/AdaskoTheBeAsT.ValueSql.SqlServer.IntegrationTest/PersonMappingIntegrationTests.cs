using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class PersonMappingIntegrationTests
{
    private const string SelectAllInOrder =
        "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId FROM dbo.Person ORDER BY Id";

    private const string SelectRow1InOrder =
        "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId FROM dbo.Person WHERE Id = 1";

    private const string SelectRow2InOrder =
        "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId FROM dbo.Person WHERE Id = 2";

    private const string SelectAllReversed =
        "SELECT ExternalId, CreatedAt, IsActive, Ticks, Ratio, Score, Flag, Grade, Nickname, Name, Id FROM dbo.Person ORDER BY Id";

    private static readonly Guid AliceExternalId = new("11111111-1111-1111-1111-111111111111");
    private static readonly DateTime AliceCreatedAt = new(2024, 1, 1, 8, 30, 0, DateTimeKind.Unspecified);

    private readonly SqlServerContainerFixture _fixture;

    public PersonMappingIntegrationTests(SqlServerContainerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task MapFast_ShouldMapAllColumns_WhenSelectMatchesDeclarationOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectRow1InOrder;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var mapper = default(PersonMapper);
        var hasRow = await reader.ReadAsync(ct);
        hasRow.Should().BeTrue();
        var person = mapper.MapFast(reader);

        AssertIsAlice(person);
    }

    [Fact]
    public async Task MapWithOrdinals_ShouldMapCorrectly_WhenSelectColumnsAreReordered()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAllReversed;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var mapper = default(PersonMapper);
        var ordinals = new PersonMapper.Ordinals(reader);
        var people = new List<Person>();
        while (await reader.ReadAsync(ct))
        {
            people.Add(mapper.MapWithOrdinals(reader, in ordinals));
        }

        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
        AssertIsAlice(people[0]);
    }

    [Fact]
    public async Task ReadAllBufferedAsync_ShouldReturnEverySeededRow()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAllInOrder;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var people = await ValueSqlBulkReader.ReadAllBufferedAsync<Person, PersonMapper>(
            reader,
            default(PersonMapper),
            cancellationToken: ct);

        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
        AssertIsAlice(people[0]);
    }

    [Fact]
    public async Task ReadAllWithKnownCountSync_ShouldAppendRemainder_WhenMoreRowsThanExpected()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAllInOrder;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var people = ValueSqlBulkReader.ReadAllWithKnownCountSync<Person, PersonMapper>(reader, default(PersonMapper), expectedCount: 2);

        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
    }

    [Fact]
    public async Task ReadAllWithKnownCountSync_ShouldTrimToActual_WhenFewerRowsThanExpected()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAllInOrder;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var people = ValueSqlBulkReader.ReadAllWithKnownCountSync<Person, PersonMapper>(reader, default(PersonMapper), expectedCount: 50);

        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
    }

    [Fact]
    public async Task MapFast_ShouldReturnNulls_ForNullableColumns()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectRow2InOrder;
        await using var reader = await command.ExecuteReaderAsync(ct);

        var mapper = default(PersonMapper);
        var hasRow = await reader.ReadAsync(ct);
        hasRow.Should().BeTrue();
        var person = mapper.MapFast(reader);

        person.Id.Should().Be(2);
        person.Name.Should().Be("Bob");
        person.Nickname.Should().BeNull();
        person.Grade.Should().Be('B');
        person.Flag.Should().BeNull();
        person.IsActive.Should().BeFalse();
    }

    private static void AssertIsAlice(Person person)
    {
        person.Id.Should().Be(1);
        person.Name.Should().Be("Alice");
        person.Nickname.Should().Be("Ali");
        person.Grade.Should().Be('A');
        person.Flag.Should().Be('X');
        person.Score.Should().Be(95.5m);
        person.Ratio.Should().Be(1.5d);
        person.Ticks.Should().Be(1000L);
        person.IsActive.Should().BeTrue();
        person.CreatedAt.Should().Be(AliceCreatedAt);
        person.ExternalId.Should().Be(AliceExternalId);
    }
}
