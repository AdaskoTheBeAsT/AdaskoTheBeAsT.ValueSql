using System.Data;
using System.Linq;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class PagingIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string SelectPage =
        "SELECT Id, Name, Nickname, IsActive FROM dbo.Person WHERE Id >= @minId " +
        "ORDER BY Id OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;";

    private const string SelectPageWithCount = SelectPage + " SELECT COUNT(*) FROM dbo.Person WHERE Id >= @minId;";

    private const string SelectTopWithCount =
        "SELECT TOP (@top) Id, Name, Nickname, IsActive FROM dbo.Person ORDER BY Id; SELECT COUNT(*) FROM dbo.Person;";

    private static readonly int[] FirstThreeIds = [1, 2, 3];
    private static readonly int[] SecondPageIds = [3, 4];

    private readonly SqlServerContainerFixture _fixture = fixture;

    [Fact]
    public async Task QueryPagedAsync_ShouldApplyCustomParameters_WhenPageSizeIsEstimatedAsync()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = await ValueSqlReader.QueryPagedAsync<PersonStruct, PersonStructMapper>(
            connection,
            SelectTopWithCount,
            default,
            AddTop,
            estimatedPageSize: 1,
            TestContext.Current.CancellationToken);

        page.Items.Select(static person => person.Id).Should().Equal(FirstThreeIds);
        page.TotalCount.Should().Be(SqlServerContainerFixture.SeededRowCount);
    }

    [Fact]
    public void QueryPagedSync_ShouldApplyCustomParameters_WhenPageSizeIsEstimated()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = ValueSqlReader.QueryPagedSync<PersonStruct, PersonStructMapper>(
            connection,
            SelectTopWithCount,
            default,
            AddTop,
            estimatedPageSize: 1);

        page.Items.Select(static person => person.Id).Should().Equal(FirstThreeIds);
        page.TotalCount.Should().Be(SqlServerContainerFixture.SeededRowCount);
    }

    [Fact]
    public async Task QueryPagedAsync_ShouldCombineSkipTakeWithCustomParametersAsync()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = await ValueSqlReader.QueryPagedAsync<PersonStruct, PersonStructMapper>(
            connection,
            SelectPageWithCount,
            default,
            skip: 1,
            take: 2,
            AddMinId,
            TestContext.Current.CancellationToken);

        page.Items.Select(static person => person.Id).Should().Equal(SecondPageIds);
        page.TotalCount.Should().Be(4);
    }

    [Fact]
    public void QueryPagedSync_ShouldCombineSkipTakeWithCustomParameters()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = ValueSqlReader.QueryPagedSync<PersonStruct, PersonStructMapper>(
            connection,
            SelectPageWithCount,
            default,
            skip: 1,
            take: 2,
            AddMinId);

        page.Items.Select(static person => person.Id).Should().Equal(SecondPageIds);
        page.TotalCount.Should().Be(4);
    }

    [Fact]
    public async Task QueryPagedAsync_ShouldReportZeroTotal_WhenCountResultSetIsMissingAsync()
    {
        await using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = await ValueSqlReader.QueryPagedAsync<PersonStruct, PersonStructMapper>(
            connection,
            SelectPage,
            default,
            skip: 1,
            take: 2,
            AddMinId,
            TestContext.Current.CancellationToken);

        page.Items.Should().HaveCount(2);
        page.TotalCount.Should().Be(0);
    }

    [Fact]
    public void QueryPagedSync_ShouldReportZeroTotal_WhenCountResultSetIsMissing()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);

        var page = ValueSqlReader.QueryPagedSync<PersonStruct, PersonStructMapper>(
            connection,
            SelectPage,
            default,
            skip: 1,
            take: 2,
            AddMinId);

        page.Items.Should().HaveCount(2);
        page.TotalCount.Should().Be(0);
    }

    private static void AddTop(SqlCommand command) =>
        command.Parameters.Add("@top", SqlDbType.Int).Value = 3;

    private static void AddMinId(SqlCommand command) =>
        command.Parameters.Add("@minId", SqlDbType.Int).Value = 2;
}
