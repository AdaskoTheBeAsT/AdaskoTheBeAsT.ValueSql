using AdaskoTheBeAsT.ValueSql.SourceGenerator.Builders;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class AdvancedSqlBuilderTests
{
    private const string Template =
        "INSERT (/**insert**/) VALUES (/**values**/); SELECT /**select**/; UPDATE SET /**set**/ WHERE /**where**/;";

    [Fact]
    public void AddTemplate_ShouldReplaceEveryPlaceholder_WhenClausesAreSet()
    {
        var builder = new AdvancedSqlBuilder()
            .Insert("Id, Name")
            .Values("@Id, @Name")
            .Select("Id")
            .Set("Name = @Name")
            .Where("Id = @Id")
            .AddTemplate(Template);

        builder.RawSql.Should().Be(
            "INSERT (Id, Name) VALUES (@Id, @Name); SELECT Id; UPDATE SET Name = @Name WHERE Id = @Id;");
    }

    [Fact]
    public void AddTemplate_ShouldKeepPlaceholders_WhenClausesAreMissing()
    {
        new AdvancedSqlBuilder().AddTemplate(Template).RawSql.Should().Be(Template);
    }

    [Fact]
    public void AddTemplate_ShouldAppend_WhenCalledRepeatedly()
    {
        var builder = new AdvancedSqlBuilder()
            .Select("1")
            .AddTemplate("SELECT /**select**/;")
            .Select("2")
            .AddTemplate("SELECT /**select**/;");

        builder.RawSql.Should().Be("SELECT 1;SELECT 2;");
    }
}
