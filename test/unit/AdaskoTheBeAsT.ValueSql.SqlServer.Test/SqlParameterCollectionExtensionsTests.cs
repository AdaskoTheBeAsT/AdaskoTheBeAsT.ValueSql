using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Microsoft.Data.SqlClient.Server;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class SqlParameterCollectionExtensionsTests
{
    private const string ParameterName = "@Items";

    [Fact]
    public void AddTableValuedParameter_ShouldAddStructuredParameter_WithRecords()
    {
        using var command = new SqlCommand();
        TvpStructItem[] items = [new(1, "SKU-1", 2.5), new(2, "SKU-2", 4.0)];

        var parameter = command.Parameters.AddTableValuedParameter(ParameterName, items, default(TvpStructItemTvpMapper));

        command.Parameters.Cast<SqlParameter>().Should().ContainSingle().Which.Should().BeSameAs(parameter);
        parameter.ParameterName.Should().Be(ParameterName);
        parameter.SqlDbType.Should().Be(SqlDbType.Structured);
        parameter.TypeName.Should().Be("dbo.StructItemType");
        parameter.Value.Should().BeAssignableTo<IEnumerable<SqlDataRecord>>()
            .Which.Select(static record => record.GetInt32(0)).Should().Equal(1, 2);
    }

    [Fact]
    public void AddTableValuedParameter_ShouldSendNull_WhenThereAreNoRows()
    {
        using var command = new SqlCommand();

        var fromArray = command.Parameters.AddTableValuedParameter("@Array", Array.Empty<TvpStructItem>(), default(TvpStructItemTvpMapper));
        var fromQuery = command.Parameters.AddTableValuedParameter("@Query", Enumerable.Empty<TvpStructItem>().Where(static _ => true), default(TvpStructItemTvpMapper));

        fromArray.Value.Should().BeNull();
        fromQuery.Value.Should().BeNull();
        fromQuery.SqlDbType.Should().Be(SqlDbType.Structured);
        fromQuery.TypeName.Should().Be("dbo.StructItemType");
    }

    [Fact]
    public void AddTableValuedParameter_ShouldRunLazyQueryOnce()
    {
        using var command = new SqlCommand();
        var executions = 0;
        var query = Enumerable.Range(1, 3).Select(id =>
        {
            executions++;
            return new TvpStructItem(id, "SKU", id);
        });

        var parameter = command.Parameters.AddTableValuedParameter(ParameterName, query, default(TvpStructItemTvpMapper));
        var records = parameter.Value.Should().BeAssignableTo<IEnumerable<SqlDataRecord>>().Subject;

        records.Count().Should().Be(3);
        records.Count().Should().Be(3);
        executions.Should().Be(3);
    }

    [Fact]
    public void AddTableValuedParameter_ShouldRejectMissingArguments()
    {
        using var command = new SqlCommand();
        var parameters = command.Parameters;
        TvpStructItem[] items = [];

        var withoutParameters = () => default(SqlParameterCollection)!.AddTableValuedParameter(ParameterName, items, default(TvpStructItemTvpMapper));
        var withoutName = () => parameters.AddTableValuedParameter(string.Empty, items, default(TvpStructItemTvpMapper));
        var withoutItems = () => parameters.AddTableValuedParameter(ParameterName, default(IEnumerable<TvpStructItem>)!, default(TvpStructItemTvpMapper));

        withoutParameters.Should().Throw<ArgumentNullException>().WithParameterName(nameof(parameters));
        withoutName.Should().Throw<ArgumentException>().WithParameterName("parameterName");
        withoutItems.Should().Throw<ArgumentNullException>().WithParameterName(nameof(items));
        parameters.Count.Should().Be(0);
    }
}
