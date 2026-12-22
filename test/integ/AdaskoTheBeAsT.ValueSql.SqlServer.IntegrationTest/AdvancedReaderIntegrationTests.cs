using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[Collection(SqlServerCollection.Name)]
public sealed class AdvancedReaderIntegrationTests(SqlServerContainerFixture fixture)
{
    private const string SelectAllPersons =
        "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId FROM dbo.Person ORDER BY Id";

    private const string SelectAllPersonsReversed =
        "SELECT ExternalId, CreatedAt, IsActive, Ticks, Ratio, Score, Flag, Grade, Nickname, Name, Id FROM dbo.Person ORDER BY Id";

    private const string SelectPersonStructs =
        "SELECT Id, Name, Nickname, IsActive FROM dbo.Person ORDER BY Id";

    private const string SelectNullableSamples =
        "SELECT Id, BoolVal, ByteVal, ShortVal, IntVal, LongVal, FloatVal, DoubleVal, MoneyVal, DecimalVal, GuidVal, StringVal, CharVal, DateTimeVal, DateTimeOffsetVal, TimeSpanVal, BinaryVal FROM dbo.NullableSample ORDER BY Id";

    private const string SelectCatalogItems =
        "SELECT Id, Name, Category, Region FROM dbo.CatalogItem ORDER BY Id";

    private const string FirstPersonName = "Alice";

    private readonly SqlServerContainerFixture _fixture = fixture;

    [Fact]
    public async Task GeneratedBatchReadAll_ShouldWorkAsyncAndSync_WithSequentialAccessAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectAllPersons;

        var mapper = default(PersonMapper);
        await using var reader = await command.ExecuteReaderAsync(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult,
            ct);

        var people = await mapper.ReadAllAsync(reader, cancellationToken: ct);
        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
        people[0].Name.Should().Be(FirstPersonName);
        people[4].Name.Should().Be("Eve");
    }

    [Fact]
    public void GeneratedBatchReadAllSync_AndReadAllInto_ShouldWorkWithSequentialAccess()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = SelectAllPersons;

        var mapper = default(PersonMapper);
        using (var reader = command.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult))
        {
            var people = mapper.ReadAllSync(reader);
            people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
            people[1].Nickname.Should().BeNull();
        }

        using (var reader = command.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult))
        {
            var buffer = new Person[2];
            var total = 0;
            int read;
            while ((read = mapper.ReadAllInto(reader, buffer)) > 0)
            {
                total += read;
            }

            total.Should().Be(SqlServerContainerFixture.SeededRowCount);
        }
    }

    [Fact]
    public async Task ReadAllWithOrdinals_ShouldDetectSequentialAndHandleReorderedColumnsAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        var mapper = default(PersonMapper);

        await using (var cmdSeq = connection.CreateCommand())
        {
            cmdSeq.CommandText = SelectAllPersons;
            await using var reader = await cmdSeq.ExecuteReaderAsync(CommandBehavior.SingleResult, ct);
            var ordinals = new PersonMapper.Ordinals(reader);
            ordinals.IsSequential.Should().BeTrue();
        }

        await using (var cmdRev = connection.CreateCommand())
        {
            cmdRev.CommandText = SelectAllPersonsReversed;
            await using var reader = await cmdRev.ExecuteReaderAsync(CommandBehavior.SingleResult, ct);
            var ordinals = new PersonMapper.Ordinals(reader);
            ordinals.IsSequential.Should().BeFalse();

            var people = await mapper.ReadAllWithOrdinalsAsync(reader, cancellationToken: ct);
            people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
            people[0].Id.Should().Be(1);
            people[0].Name.Should().Be(FirstPersonName);
            people[1].Id.Should().Be(2);
            people[1].Nickname.Should().BeNull();
        }
    }

    [Theory]
    [InlineData("SELECT Id, Name, Nickname, IsActive FROM dbo.Person ORDER BY Id", true)]
    [InlineData("SELECT Id, Name, Nickname, IsActive, Score, N'x' AS Name FROM dbo.Person ORDER BY Id", true)]
    [InlineData("SELECT Id AS ID, Name AS name, Nickname, IsActive FROM dbo.Person ORDER BY Id", true)]
    [InlineData("SELECT Id, Nickname, Name, IsActive FROM dbo.Person ORDER BY Id", false)]
    [InlineData("SELECT Score, Id, Name, Nickname, IsActive FROM dbo.Person ORDER BY Id", false)]
    public void ReadAllWithOrdinals_ShouldMapByName_ForAnyColumnLayout(string sql, bool isSequential)
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
#pragma warning disable CA2100, SCS0002 // The SQL comes from constants declared in this class
        command.CommandText = sql;
#pragma warning restore CA2100, SCS0002
        using var reader = command.ExecuteReader(CommandBehavior.SingleResult);

        new PersonStructMapper.Ordinals(reader).IsSequential.Should().Be(isSequential);
        var people = default(PersonStructMapper).ReadAllWithOrdinalsSync(reader);

        people.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);
        people[0].Should().Be(new PersonStruct(1, FirstPersonName, "Ali", IsActive: true));
        people[1].Should().Be(new PersonStruct(2, "Bob", Nickname: null, IsActive: false));
    }

    [Fact]
    public void Ordinals_ShouldThrow_WhenColumnIsMissing()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Nickname FROM dbo.Person";
        using var reader = command.ExecuteReader(CommandBehavior.SingleResult);

#pragma warning disable AccessToDisposedClosure // The delegate runs before the reader is disposed
        var resolve = () => new PersonStructMapper.Ordinals(reader);
#pragma warning restore AccessToDisposedClosure

        resolve.Should().Throw<IndexOutOfRangeException>().WithMessage("*IsActive*");
    }

    [Fact]
    public async Task ValueSqlReader_QueryAndFirstOrDefault_ShouldWorkForClassesAndStructsAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);

        var all = await ValueSqlReader.QueryAsync<Person, PersonMapper>(
            connection,
            SelectAllPersons,
            default,
            cancellationToken: ct);
        all.Should().HaveCount(SqlServerContainerFixture.SeededRowCount);

        var firstClass = await ValueSqlReader.QueryFirstOrDefaultAsync<Person, PersonMapper>(
            connection,
            SelectAllPersons,
            default,
            cancellationToken: ct);
        firstClass.Should().NotBeNull();
        firstClass.Id.Should().Be(1);

        var firstStruct = await ValueSqlReader.QueryFirstOrDefaultStructAsync<PersonStruct, PersonStructMapper>(
            connection,
            SelectPersonStructs,
            default,
            cancellationToken: ct);
        firstStruct.Should().NotBeNull();
        firstStruct.Value.Name.Should().Be(FirstPersonName);
        firstStruct.Value.IsActive.Should().BeTrue();

        var missingStruct = await ValueSqlReader.QueryFirstOrDefaultStructAsync<PersonStruct, PersonStructMapper>(
            connection,
            "SELECT Id, Name, Nickname, IsActive FROM dbo.Person WHERE Id = -999",
            default,
            cancellationToken: ct);
        missingStruct.Should().BeNull();
    }

    [Fact]
    public async Task ValueSqlReader_QueryPagedAsync_ShouldReturnItemsAndTotalCountAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);

        const string pagedSql =
            "SELECT Id, Name, Nickname, Grade, Flag, Score, Ratio, Ticks, IsActive, CreatedAt, ExternalId " +
            "FROM dbo.Person ORDER BY Id OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY; " +
            "SELECT COUNT(*) FROM dbo.Person;";

        var page = await ValueSqlReader.QueryPagedAsync<Person, PersonMapper>(
            connection,
            pagedSql,
            default,
            skip: 1,
            take: 2,
            cancellationToken: ct);

        page.TotalCount.Should().Be(SqlServerContainerFixture.SeededRowCount);
        page.Items.Should().HaveCount(2);
        page.Items[0].Id.Should().Be(2);
        page.Items[1].Id.Should().Be(3);
    }

    [Fact]
    public async Task ZeroGcApis_ReadInto_Buffer_Visitor_Enumerate_ShouldReadAllRowsAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        var mapper = default(PersonMapper);

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = SelectAllPersons;
            await using var reader = await cmd.ExecuteReaderAsync(
                CommandBehavior.SequentialAccess | CommandBehavior.SingleResult,
                ct);

            var chunk = new Person[2];
            var totalAsync = 0;
            int count;
            while ((count = await ValueSqlReader.ReadIntoAsync<Person, PersonMapper>(reader, mapper, chunk, ct)) > 0)
            {
                totalAsync += count;
            }

            totalAsync.Should().Be(SqlServerContainerFixture.SeededRowCount);
        }

        using var arrayBuffer = new ArrayBuffer<Person>(4);
        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = SelectAllPersons;
            await using var reader = await cmd.ExecuteReaderAsync(
                CommandBehavior.SequentialAccess | CommandBehavior.SingleResult,
                ct);

            var added = await ValueSqlReader.ReadIntoBufferAsync(reader, mapper, arrayBuffer, ct);
            added.Should().Be(SqlServerContainerFixture.SeededRowCount);
            arrayBuffer.Count.Should().Be(SqlServerContainerFixture.SeededRowCount);
            arrayBuffer.WrittenSpan[0].Name.Should().Be(FirstPersonName);
        }

        arrayBuffer.Reset();
        arrayBuffer.Count.Should().Be(0);
    }

    [Fact]
    public void ZeroGcSyncApis_ForEachAndEnumerate_ShouldProcessAllRows()
    {
        using var connection = new SqlConnection(_fixture.ConnectionString);
        connection.Open();
        var mapper = default(PersonMapper);

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = SelectAllPersons;
            using var reader = cmd.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult);

            var visitor = default(PersonIdSumVisitor);
            var visited = ValueSqlReader.ForEachSync<Person, PersonMapper, PersonIdSumVisitor>(reader, mapper, ref visitor);
            visited.Should().Be(SqlServerContainerFixture.SeededRowCount);
            visitor.Count.Should().Be(5);
            visitor.Sum.Should().Be(15);
        }

        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = SelectAllPersons;
            using var reader = cmd.ExecuteReader(CommandBehavior.SequentialAccess | CommandBehavior.SingleResult);

            var names = new List<string>();
            foreach (var person in ValueSqlReader.EnumerateSync<Person, PersonMapper>(reader, mapper))
            {
                names.Add(person.Name);
            }

            names.Should().Equal(FirstPersonName, "Bob", "Cara", "Dan", "Eve");
        }
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public async Task NullableGettersAndBinary_ShouldHandleValuesAndNulls_UnderBothCommandBehaviorsAsync(
        CommandBehavior behavior)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectNullableSamples;

        var mapper = default(NullableSampleMapper);
        await using var reader = await command.ExecuteReaderAsync(behavior | CommandBehavior.SingleResult, ct);
        var rows = await mapper.ReadAllAsync(reader, cancellationToken: ct);

        rows.Should().HaveCount(2);

        AssertPopulatedNullableSample(rows[0]);
        AssertNullNullableSample(rows[1]);
    }

    [Theory]
    [InlineData(CommandBehavior.Default)]
    [InlineData(CommandBehavior.SequentialAccess)]
    public async Task BinaryReaderExtensions_ShouldReadBlobAndHandleNullsAsync(CommandBehavior behavior)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT BinaryVal FROM dbo.NullableSample ORDER BY Id";

        await using (var reader = await command.ExecuteReaderAsync(behavior | CommandBehavior.SingleResult, ct))
        {
            (await reader.ReadAsync(ct)).Should().BeTrue();
            await using var stream = await reader.GetBinaryAsStreamOrNullAsync(0, cancellationToken: ct);
            stream.Should().NotBeNull();
            stream.ToArray().Should().Equal(0xDE, 0xAD, 0xBE, 0xEF);

            (await reader.ReadAsync(ct)).Should().BeTrue();
            await using var nullStream = await reader.GetBinaryAsStreamOrNullAsync(0, cancellationToken: ct);
            nullStream.Should().BeNull();
        }

        await using (var reader = await command.ExecuteReaderAsync(behavior | CommandBehavior.SingleResult, ct))
        {
            (await reader.ReadAsync(ct)).Should().BeTrue();
            using var rented = reader.GetBinaryAsRentedBytes(0);
            rented.IsEmpty.Should().BeFalse();
            rented.ToArray().Should().Equal(0xDE, 0xAD, 0xBE, 0xEF);

            (await reader.ReadAsync(ct)).Should().BeTrue();
            using var nullRented = reader.GetBinaryAsRentedBytes(0);
            nullRented.IsEmpty.Should().BeTrue();
        }
    }

    [Fact]
    public async Task DeduplicateAttribute_ShouldShareStringInstancesAcrossRowsAsync()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(_fixture.ConnectionString);
        await connection.OpenAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = SelectCatalogItems;

        var mapper = default(CatalogRecordMapper);
        await using var reader = await command.ExecuteReaderAsync(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult,
            ct);

        var items = await mapper.ReadAllAsync(reader, cancellationToken: ct);
        items.Should().HaveCount(4);

        ReferenceEquals(items[0].Category, items[1].Category).Should().BeTrue();
        ReferenceEquals(items[0].Category, items[2].Category).Should().BeTrue();
        ReferenceEquals(items[0].Region, items[1].Region).Should().BeTrue();
        items[2].Region.Should().BeNull();
        items[3].Category.Should().Be("Books");
    }

    private static void AssertPopulatedNullableSample(NullableSample populated)
    {
        populated.Id.Should().Be(1);
        populated.BoolVal.Should().BeTrue();
        populated.ByteVal.Should().Be(7);
        populated.ShortVal.Should().Be(-123);
        populated.IntVal.Should().Be(456789);
        populated.LongVal.Should().Be(9876543210L);
        populated.FloatVal.Should().BeApproximately(1.25f, 0.001f);
        populated.DoubleVal.Should().BeApproximately(3.5d, 0.001d);
        populated.MoneyVal.Should().Be(19.99m);
        populated.DecimalVal.Should().Be(1234.5678m);
        populated.GuidVal.Should().Be(new Guid(0xaaaaaaaa, 0xbbbb, 0xcccc, 0xdd, 0xdd, 0xee, 0xee, 0xee, 0xee, 0xee, 0xee));
        populated.StringVal.Should().Be("Hello");
        populated.CharVal.Should().Be('Z');
        populated.DateTimeVal.Should().Be(new DateTime(2025, 3, 15, 14, 30, 0, DateTimeKind.Unspecified));
        populated.DateTimeOffsetVal.Should().Be(new DateTimeOffset(2025, 3, 15, 14, 30, 0, TimeSpan.FromHours(2)));
        populated.TimeSpanVal.Should().Be(new TimeSpan(9, 15, 30));
        populated.BinaryVal.Should().Equal(0xDE, 0xAD, 0xBE, 0xEF);
    }

    private static void AssertNullNullableSample(NullableSample nulls)
    {
        nulls.Id.Should().Be(2);
        nulls.BoolVal.Should().BeNull();
        nulls.ByteVal.Should().BeNull();
        nulls.ShortVal.Should().BeNull();
        nulls.IntVal.Should().BeNull();
        nulls.LongVal.Should().BeNull();
        nulls.FloatVal.Should().BeNull();
        nulls.DoubleVal.Should().BeNull();
        nulls.MoneyVal.Should().BeNull();
        nulls.DecimalVal.Should().BeNull();
        nulls.GuidVal.Should().BeNull();
        nulls.StringVal.Should().BeNull();
        nulls.CharVal.Should().BeNull();
        nulls.DateTimeVal.Should().BeNull();
        nulls.DateTimeOffsetVal.Should().BeNull();
        nulls.TimeSpanVal.Should().BeNull();
        nulls.BinaryVal.Should().BeNull();
    }
}
