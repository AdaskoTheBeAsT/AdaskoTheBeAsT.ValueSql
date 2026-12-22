using System;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class BinaryBufferPoolTests
{
    private static readonly byte[] Data = [1, 2, 3, 4, 5];

    [Fact]
    public void GetStream_ShouldReturnEmptyStream_WithRequestedCapacity()
    {
        const int capacity = 200_000;
        using var stream = BinaryBufferPool.GetStream(capacity);

        stream.Length.Should().Be(0);
        stream.Capacity.Should().BeGreaterThanOrEqualTo(capacity);
    }

    [Fact]
    public void GetStream_ShouldCopySpan_AndRewind()
    {
        using var stream = BinaryBufferPool.GetStream(Data.AsSpan());

        stream.Position.Should().Be(0);
        stream.ToArray().Should().Equal(Data);
    }

    [Fact]
    public void GetStream_ShouldCopyRequestedPartOfArray_AndRewind()
    {
        using var stream = BinaryBufferPool.GetStream(Data, offset: 1, count: 3);

        stream.Position.Should().Be(0);
        stream.ToArray().Should().Equal(2, 3, 4);
    }
}
