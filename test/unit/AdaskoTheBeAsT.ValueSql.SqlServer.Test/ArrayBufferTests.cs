using System;
using System.Globalization;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class ArrayBufferTests
{
    [Fact]
    public void Add_ShouldGrowFromZeroCapacity_AndKeepItems()
    {
        using var buffer = new ArrayBuffer<int>(0);
        buffer.Capacity.Should().Be(0);

        var expected = Enumerable.Range(0, 100).ToArray();
#pragma warning disable RCS1235 // The test verifies growth through Add, so AddRange must not replace it
        foreach (var item in expected)
        {
            buffer.Add(item);
        }
#pragma warning restore RCS1235

        buffer.Count.Should().Be(expected.Length);
        buffer.Capacity.Should().BeGreaterThanOrEqualTo(expected.Length);
        buffer.WrittenMemory.ToArray().Should().Equal(expected);
    }

    [Fact]
    public void AddRange_ShouldGrow_WhenItemsExceedCapacity()
    {
        using var buffer = new ArrayBuffer<string>(1);
        buffer.Add("first");
        var items = Enumerable.Range(0, 200).Select(static i => string.Create(CultureInfo.InvariantCulture, $"item-{i}")).ToArray();

        buffer.AddRange(items);

        string[] expected = ["first", .. items];
        buffer.ToArray().Should().Equal(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1000)]
    public void GetSpan_ShouldReturnAtLeastRequestedLength(int sizeHint)
    {
        using var buffer = new ArrayBuffer<int>(0);

        buffer.GetSpan(sizeHint).Length.Should().BeGreaterThanOrEqualTo(Math.Max(1, sizeHint));
    }

    [Fact]
    public void EnsureCapacity_ShouldNotShrink()
    {
        using var buffer = new ArrayBuffer<int>(64);
        var capacity = buffer.Capacity;

        buffer.EnsureCapacity(1);
        buffer.Capacity.Should().Be(capacity);

        buffer.EnsureCapacity(capacity + 1);
        buffer.Capacity.Should().BeGreaterThan(capacity);
    }

    [Fact]
    public void Advance_ShouldThrow_WhenCountIsNegativeOrExceedsCapacity()
    {
        using var buffer = new ArrayBuffer<int>(4);
        var tooMany = buffer.Capacity + 1;

#pragma warning disable AccessToDisposedClosure, IDISP013 // The delegates run before the buffer is disposed
        var negative = () => buffer.Advance(-1);
        var beyondCapacity = () => buffer.Advance(tooMany);
#pragma warning restore AccessToDisposedClosure, IDISP013

        negative.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("count");
        beyondCapacity.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("count");
        buffer.Count.Should().Be(0);
    }

    [Fact]
    public void ToArrayAndToList_ShouldBeEmpty_WhenNothingWasWritten()
    {
        using var buffer = new ArrayBuffer<int>();

        buffer.ToArray().Should().BeEmpty();
        buffer.ToList().Should().BeEmpty();
    }

    [Fact]
    public void Dispose_ShouldReleaseStorage_AndBeIdempotent()
    {
#pragma warning disable IDISP016, IDISP017, S3966 // Intentionally verifying state after repeated Dispose
        var buffer = new ArrayBuffer<int>(4);
        buffer.Add(1);
        buffer.Dispose();
        buffer.Dispose();

        buffer.Count.Should().Be(0);
        buffer.Capacity.Should().Be(0);
#pragma warning restore IDISP016, IDISP017, S3966
    }
}
