using System.Data;
using System.Linq;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

/// <summary>
/// Every test passes a closed connection, so opening it is part of the verified behavior.
/// </summary>
[Collection(SqlServerCollection.Name)]
public sealed class QueryIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string PersonColumns =
        "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId FROM dbo.Person ";

    private const string SelectAllPersons = PersonColumns + "ORDER BY Id";
    private const string SelectSecondPerson = PersonColumns + "WHERE Id = 2";
    private const string SelectMissingPerson = PersonColumns + "WHERE Id = -999";
    private const string SelectSecondPersonStruct = "SELECT Id, Name, Nickname, IsActive FROM dbo.Person WHERE Id = 2";
    private const string SelectMissingPersonStruct = "SELECT Id, Name, Nickname, IsActive FROM dbo.Person WHERE Id = -999";
    private const string SecondPersonName = "Bob";

    private static readonly int[] AllPersonIds = [1, 2, 3, 4, 5];

    private readonly SqlServerContainerFixture _fixture = fixture;

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public async Task QueryAsync_ShouldReturnAllRows_ForAnyRowCountEstimateAsync(int? estimatedRowCount)
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var people = await ValueSqlReader.QueryAsync<Person, PersonMapper>(
            connection,
            SelectAllPersons,
            default,
            CreateOptions(estimatedRowCount),
            TestContext.Current.CancellationToken);

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
        connection.State.Should().Be(ConnectionState.Open);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(100)]
    public void QuerySync_ShouldReturnAllRows_ForAnyRowCountEstimate(int? estimatedRowCount)
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var people = ValueSqlReader.QuerySync<Person, PersonMapper>(
            connection,
            SelectAllPersons,
            default,
            CreateOptions(estimatedRowCount));

        people.Select(static person => person.Id).Should().Equal(AllPersonIds);
        connection.State.Should().Be(ConnectionState.Open);
    }

    [Fact]
    public async Task QueryFirstOrDefaultAsync_ShouldReturnRowOrNullAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var found = await ValueSqlReader.QueryFirstOrDefaultAsync<Person, PersonMapper>(
            connection,
            SelectSecondPerson,
            default,
            ct);
        var missing = await ValueSqlReader.QueryFirstOrDefaultAsync<Person, PersonMapper>(
            connection,
            SelectMissingPerson,
            default,
            ct);

        found.Should().NotBeNull();
        found.Name.Should().Be(SecondPersonName);
        missing.Should().BeNull();
    }

    [Fact]
    public void QueryFirstOrDefaultSync_ShouldReturnRowOrNull()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var found = ValueSqlReader.QueryFirstOrDefaultSync<Person, PersonMapper>(connection, SelectSecondPerson, default);
        var missing = ValueSqlReader.QueryFirstOrDefaultSync<Person, PersonMapper>(connection, SelectMissingPerson, default);

        found.Should().NotBeNull();
        found.Name.Should().Be(SecondPersonName);
        missing.Should().BeNull();
    }

    [Fact]
    public async Task QueryFirstOrDefaultStructAsync_ShouldReturnRowAsync()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var found = await ValueSqlReader.QueryFirstOrDefaultStructAsync<PersonStruct, PersonStructMapper>(
            connection,
            SelectSecondPersonStruct,
            default,
            TestContext.Current.CancellationToken);

        found.Should().NotBeNull();
        found.Value.Name.Should().Be(SecondPersonName);
    }

    [Fact]
    public void QueryFirstOrDefaultStructSync_ShouldReturnRowOrNull()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var found = ValueSqlReader.QueryFirstOrDefaultStructSync<PersonStruct, PersonStructMapper>(
            connection,
            SelectSecondPersonStruct,
            default);
        var missing = ValueSqlReader.QueryFirstOrDefaultStructSync<PersonStruct, PersonStructMapper>(
            connection,
            SelectMissingPersonStruct,
            default);

        found.Should().NotBeNull();
        found.Value.Name.Should().Be(SecondPersonName);
        missing.Should().BeNull();
    }

    private static ValueSqlOptions? CreateOptions(int? estimatedRowCount) =>
        estimatedRowCount is { } count ? new ValueSqlOptions { EstimatedRowCount = count } : null;
}
