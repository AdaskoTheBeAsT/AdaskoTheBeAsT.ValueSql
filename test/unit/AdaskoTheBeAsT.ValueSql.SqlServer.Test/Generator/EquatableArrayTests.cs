using System.Collections;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.SourceGenerator;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test.Generator;

public sealed class EquatableArrayTests
{
    [Fact]
    public void Equality_ShouldCompareElements_NotReferences()
    {
        var first = new EquatableArray<string>(["a", "b"]);
        var second = new EquatableArray<string>(["a", "b"]);

        (first == second).Should().BeTrue();
        (first != second).Should().BeFalse();
        first.Equals((object)second).Should().BeTrue();
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Theory]
    [InlineData("a")]
    [InlineData("a,c")]
    [InlineData("b,a")]
    [InlineData("a,b,c")]
    public void Equality_ShouldBeFalse_WhenElementsDiffer(string otherItems)
    {
        var first = new EquatableArray<string>(["a", "b"]);
        var second = new EquatableArray<string>(otherItems.Split(','));

        (first == second).Should().BeFalse();
        (first != second).Should().BeTrue();
        first.Equals((object)second).Should().BeFalse();
        first.GetHashCode().Should().NotBe(second.GetHashCode());
    }

    [Fact]
    public void Equals_ShouldBeFalse_ForOtherTypes()
    {
        new EquatableArray<string>(["a"]).Equals(new object()).Should().BeFalse();
    }

    [Fact]
    public void Default_ShouldBehaveLikeEmptyArray()
    {
        var array = default(EquatableArray<string>);

        array.Count.Should().Be(0);
        array.GetHashCode().Should().Be(0);
        array.Should().BeEmpty();
        (array == new EquatableArray<string>([])).Should().BeTrue();
    }

    [Fact]
    public void Enumeration_ShouldReturnItemsInOrder()
    {
        var array = new EquatableArray<string>(["a", "b"]);

        array[1].Should().Be("b");
        array.Should().Equal("a", "b");
        ((IEnumerable)array).Cast<string>().Should().Equal("a", "b");
    }
}
