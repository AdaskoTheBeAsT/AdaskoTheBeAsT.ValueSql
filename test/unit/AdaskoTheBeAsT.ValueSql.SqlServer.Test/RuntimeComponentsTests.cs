using System;
using System.Data;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class RuntimeComponentsTests
{
    [Fact]
    public void ValueSqlOptions_Presets_ShouldHaveExpectedCommandBehaviors()
    {
        ValueSqlOptions.Default.UseSequentialAccess.Should().BeTrue();
        ValueSqlOptions.Default.UseSingleResult.Should().BeTrue();
        ValueSqlOptions.Default.ToCommandBehavior().Should().Be(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult);

        ValueSqlOptions.Buffered.UseSequentialAccess.Should().BeFalse();
        ValueSqlOptions.Buffered.UseSingleResult.Should().BeTrue();
        ValueSqlOptions.Buffered.ToCommandBehavior().Should().Be(CommandBehavior.SingleResult);

        ValueSqlOptions.SingleRow.ToCommandBehavior().Should().Be(
            CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow);

        var custom = new ValueSqlOptions
        {
            UseSequentialAccess = true,
            CloseConnection = true,
            EstimatedRowCount = 250,
        };
        custom.ToCommandBehavior().Should().Be(
            CommandBehavior.SequentialAccess | CommandBehavior.CloseConnection);
        custom.EstimatedRowCount.Should().Be(250);
    }

    [Fact]
    public void ValueSqlStringCache_ShouldDeduplicateStrings_AndHandleEdgeCases()
    {
        const string category = "Electronics";
        using var cache = new ValueSqlStringCache();

        var firstSpan = cache.GetOrAdd(category.AsSpan());
        var secondSpan = cache.GetOrAdd(category.AsSpan());
        ReferenceEquals(firstSpan, secondSpan).Should().BeTrue();

        var freshCopy = new string(category.ToCharArray());
        var deduped = cache.GetOrAdd(freshCopy);
        ReferenceEquals(firstSpan, deduped).Should().BeTrue();

        ReferenceEquals(string.Empty, cache.GetOrAdd([])).Should().BeTrue();
        ReferenceEquals(string.Empty, cache.GetOrAdd(string.Empty)).Should().BeTrue();

        var longValue = new string('A', 200);
        var longCopy = new string('A', 200);
        ReferenceEquals(cache.GetOrAdd(longValue), longValue).Should().BeTrue();
        ReferenceEquals(cache.GetOrAdd(longCopy), longCopy).Should().BeTrue();
        cache.GetOrAdd(longValue.AsSpan()).Should().Be(longValue).And.NotBeSameAs(cache.GetOrAdd(longValue.AsSpan()));

        cache.Clear();
        var afterClear = new string(category.ToCharArray());
        ReferenceEquals(cache.GetOrAdd(afterClear), afterClear).Should().BeTrue();
    }

    [Fact]
    public void ValueSqlStringCache_Dispose_ShouldBeIdempotent()
    {
        var act = static () =>
        {
#pragma warning disable IDISP016, IDISP017, S3966 // Intentionally verifying Dispose idempotency
            var cache = new ValueSqlStringCache();
            cache.GetOrAdd("SampleValue");
            cache.Dispose();
            cache.Dispose();
#pragma warning restore IDISP016, IDISP017, S3966
        };

        act.Should().NotThrow();
    }

    [Fact]
    public void ArrayBuffer_ShouldSupportSpanWriteAndClearReferencesOnReset()
    {
        using var buffer = new ArrayBuffer<string>(4);
        buffer.Add("alpha");
        buffer.AddRange(["beta", "gamma"]);

        var span = buffer.GetSpan(2);
        span[0] = "delta";
        span[1] = "epsilon";
        buffer.Advance(2);

        buffer.Count.Should().Be(5);
        buffer.ToArray().Should().Equal("alpha", "beta", "gamma", "delta", "epsilon");
        buffer.ToList().Should().Equal("alpha", "beta", "gamma", "delta", "epsilon");

        var backingArray = buffer.GetArraySegment().Array;
        backingArray.Should().NotBeNull();
        buffer.Reset();

        buffer.Count.Should().Be(0);
        backingArray[0].Should().BeNull();
        backingArray[4].Should().BeNull();
    }

    [Fact]
    public void ArrayBuffer_ShouldThrow_WhenInitialCapacityIsNegative()
    {
        var act = static () => new ArrayBuffer<int>(-1);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ValueSqlMapperRegistry_ShouldReportMissingForUnregisteredType()
    {
        ValueSqlMapperRegistry<UnregisteredDummyDto>.TryGetFastMapper(out var mapper).Should().BeFalse();
        mapper.Should().BeNull();

        var act = static () => ValueSqlMapperRegistry<UnregisteredDummyDto>.GetRequiredFastMapper();
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ValueSqlMapperRegistry_ShouldReturnMapper_RegisteredByGeneratedModuleInitializer()
    {
        var required = ValueSqlMapperRegistry<SampleDto>.GetRequiredFastMapper();

        required.Should().BeOfType<SampleDtoMapper>();
        ValueSqlMapperRegistry<SampleDto>.FastMapper.Should().BeSameAs(required);
        ValueSqlMapperRegistry<SampleDto>.TryGetFastMapper(out var mapper).Should().BeTrue();
        mapper.Should().BeSameAs(required);
    }

    [Fact]
    public void RentedBytes_Default_ShouldBeEmptyAndSafeToDispose()
    {
        var rented = default(RentedBytes);
        rented.IsEmpty.Should().BeTrue();
        rented.Length.Should().Be(0);
        rented.Span.IsEmpty.Should().BeTrue();
        rented.Memory.IsEmpty.Should().BeTrue();
        rented.ToArray().Should().BeEmpty();
#pragma warning disable IDISP016, S3966 // Intentionally verifying default struct Dispose idempotency
        rented.Dispose();
        rented.Dispose();
#pragma warning restore IDISP016, S3966
    }
}
