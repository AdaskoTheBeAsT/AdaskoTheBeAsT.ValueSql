using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[CollectionDefinition(Name)]
public sealed class SqlServerCollection : ICollectionFixture<SqlServerContainerFixture>
{
    public const string Name = "SqlServerContainer";
}
