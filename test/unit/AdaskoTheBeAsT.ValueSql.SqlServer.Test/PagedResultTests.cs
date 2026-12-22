using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class PagedResultTests
{
    [Theory]
    [InlineData(0, true)]
    [InlineData(6, true)]
    [InlineData(7, false)]
    [InlineData(8, false)]
    public void HasMore_ShouldCompareReturnedRowsWithTotal(int skip, bool expected)
    {
        var page = new PagedResult<int>([1, 2, 3], totalCount: 10);

        page.PageSize.Should().Be(3);
        page.HasMore(skip).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 3, 0)]
    [InlineData(9, 3, 3)]
    [InlineData(10, 3, 4)]
    [InlineData(1, 50, 1)]
    public void TotalPages_ShouldRoundUp(int totalCount, int pageSize, int expected)
    {
        new PagedResult<int>([], totalCount).TotalPages(pageSize).Should().Be(expected);
    }
}
