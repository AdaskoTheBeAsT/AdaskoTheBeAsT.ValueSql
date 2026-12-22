using System.Data;
using AdaskoTheBeAsT.ValueSql.Attributes;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class ValueSqlAttributeTests
{
    [Fact]
    public void ColumnAttribute_ShouldExposeDocumentedDefaults()
    {
        var attribute = new ValueSqlColumnAttribute();

        attribute.Name.Should().BeNull();
        attribute.Length.Should().Be(-2);
        attribute.Precision.Should().Be(18);
        attribute.Scale.Should().Be(4);
        attribute.SqlType.Should().BeNull();
        attribute.DateTimePrecision.Should().Be(7);
        attribute.Deduplicate.Should().BeFalse();
    }

    [Fact]
    public void ColumnAttribute_ShouldKeepConfiguredValues()
    {
        var attribute = new ValueSqlColumnAttribute("Unit_Price")
        {
            Length = 20,
            Precision = 10,
            Scale = 2,
            SqlType = "money",
            DateTimePrecision = 3,
            Deduplicate = true,
        };

        attribute.Name.Should().Be("Unit_Price");
        attribute.Length.Should().Be(20);
        attribute.Precision.Should().Be(10);
        attribute.Scale.Should().Be(2);
        attribute.SqlType.Should().Be("money");
        attribute.DateTimePrecision.Should().Be(3);
        attribute.Deduplicate.Should().BeTrue();
    }

    [Fact]
    public void MergeAttribute_ShouldDefaultToUpsertOnDboSchema()
    {
        var attribute = new ValueSqlMergeAttribute("Stock");

        attribute.TargetTable.Should().Be("Stock");
        attribute.Schema.Should().Be("dbo");
        attribute.MatchColumns.Should().BeEmpty();
        attribute.UpdateColumns.Should().BeEmpty();
        attribute.InsertColumns.Should().BeEmpty();
        attribute.Operations.Should().Be(MergeOperations.Upsert);
        attribute.OutputAction.Should().BeFalse();
        attribute.OutputInserted.Should().BeFalse();
        attribute.OutputDeleted.Should().BeFalse();
        attribute.ParameterName.Should().Be("@Items");
        attribute.TargetAlias.Should().Be("t");
        attribute.SourceAlias.Should().Be("s");
        attribute.UpdateCondition.Should().BeNull();
        attribute.DeleteCondition.Should().BeNull();
    }

    [Fact]
    public void TvpAttribute_ShouldDefaultToSqlDataRecordMode()
    {
        var attribute = new ValueSqlTvpAttribute("dbo.StockType");

        attribute.TypeName.Should().Be("dbo.StockType");
        attribute.Schema.Should().BeNull();
        attribute.GenerationMode.Should().Be(TvpGenerationMode.SqlDataRecord);
        attribute.GenerateMigrationScript.Should().BeFalse();
        attribute.GenerateValidator.Should().BeFalse();
        attribute.ScriptFolder.Should().Be("Scripts/Tvp");
    }

    [Fact]
    public void TvpExtensionsAttribute_ShouldDefaultToItemsParameter()
    {
        var attribute = new ValueSqlTvpExtensionsAttribute { InsertSql = "INSERT INTO Stock SELECT * FROM @Items" };

        attribute.ParameterName.Should().Be("@Items");
        attribute.InsertSql.Should().Be("INSERT INTO Stock SELECT * FROM @Items");
        attribute.MergeSql.Should().BeNull();
        attribute.InsertStoredProcedure.Should().BeNull();
        attribute.MergeStoredProcedure.Should().BeNull();
        attribute.ExtensionsClassName.Should().BeNull();
    }

    [Fact]
    public void ParameterAttribute_ShouldDefaultToInputDirection()
    {
        var unnamed = new ValueSqlParameterAttribute();
        var named = new ValueSqlParameterAttribute("@Total")
        {
            DbType = DbType.Decimal,
            Size = 9,
            Direction = ParameterDirection.Output,
        };

        unnamed.Name.Should().BeNull();
        unnamed.DbType.Should().BeNull();
        unnamed.Size.Should().BeNull();
        unnamed.Direction.Should().Be(ParameterDirection.Input);
        named.Name.Should().Be("@Total");
        named.DbType.Should().Be(DbType.Decimal);
        named.Size.Should().Be(9);
        named.Direction.Should().Be(ParameterDirection.Output);
    }

    [Fact]
    public void RepositoryAttribute_ShouldGenerateAllOperationsByDefault()
    {
        var attribute = new ValueSqlRepositoryAttribute();

        attribute.ConnectionMember.Should().Be("_connection");
        attribute.Operations.Should().Be(ValueSqlOperations.All);
        attribute.GenerateAsync.Should().BeTrue();
        attribute.GenerateSync.Should().BeTrue();
    }

    [Fact]
    public void MethodAndQueryAttributes_ShouldKeepSql_AndUseDocumentedDefaults()
    {
        const string sql = "SELECT Id FROM dbo.Stock";
        var method = new ValueSqlMethodAttribute(sql);

        method.Sql.Should().Be(sql);
        method.IsStoredProcedure.Should().BeFalse();
        method.TvpParameterName.Should().Be("@Items");
        method.CommandTimeout.Should().Be(30);
        new ValueSqlQueryAttribute(sql).Sql.Should().Be(sql);
    }
}
