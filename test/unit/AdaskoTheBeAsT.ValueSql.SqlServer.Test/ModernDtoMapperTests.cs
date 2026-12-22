using System;
using System.Data;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class ModernDtoMapperTests
{
    private delegate PositionalRecordDto MapFastWithCacheDelegate(SqlDataReader reader, ValueSqlStringCache stringCache);

    [Fact]
    public void PositionalRecordMapper_ShouldMapConstructorParamsAndInitProperties_AndIgnoreAttributedProps()
    {
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(7);
        reader.Setup(r => r.GetString(1)).Returns("Widget");
        reader.Setup(r => r.GetString(2)).Returns("Hardware");
        reader.Setup(r => r.GetString(3)).Returns("Priority item");

        var mapper = default(PositionalRecordDtoMapper);

        var result = mapper.Map(reader.Object);

        result.Id.Should().Be(7);
        result.Name.Should().Be("Widget");
        result.Category.Should().Be("Hardware");
        result.Notes.Should().Be("Priority item");
        result.Computed.Should().BeNull();
    }

    [Fact]
    public void PositionalRecordMapper_ShouldExposeStringCacheOverload_WhenDeduplicateIsEnabled()
    {
        var mapper = default(PositionalRecordDtoMapper);

        MapFastWithCacheDelegate mapWithCache = mapper.MapFast;

        mapWithCache.Should().NotBeNull();
    }

    [Fact]
    public void ReadOnlyStructMapper_ShouldMapValueTypeDto()
    {
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.IsDBNull(3)).Returns(value: true);
        reader.Setup(r => r.GetInt32(0)).Returns(101);
        reader.Setup(r => r.GetInt64(1)).Returns(123456789L);
        reader.Setup(r => r.GetDouble(2)).Returns(42.5d);

        var mapper = default(ReadOnlyStructDtoMapper);

        var result = mapper.Map(reader.Object);

        result.Id.Should().Be(101);
        result.Timestamp.Should().Be(123456789L);
        result.Value.Should().Be(42.5d);
        result.Tag.Should().BeNull();
    }

    [Fact]
    public void InheritedDerivedMapper_ShouldMapBasePropertiesBeforeDerivedProperties()
    {
        var createdAt = new DateTime(2025, 6, 1, 12, 0, 0, DateTimeKind.Utc);
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(55);
        reader.Setup(r => r.GetDateTime(1)).Returns(createdAt);
        reader.Setup(r => r.GetString(2)).Returns("Derived");
        reader.Setup(r => r.GetBoolean(3)).Returns(value: true);

        var mapper = default(InheritedDerivedDtoMapper);

        var result = mapper.Map(reader.Object);

        result.Id.Should().Be(55);
        result.CreatedAt.Should().Be(createdAt);
        result.Name.Should().Be("Derived");
        result.IsActive.Should().BeTrue();
    }

    [Fact]
    public void NestedTypeMapper_ShouldGenerateNestedSafeMapperName()
    {
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(9);
        reader.Setup(r => r.GetString(1)).Returns("ABC");

        var mapper = default(NestedContainer_InnerItemMapper);

        var result = mapper.Map(reader.Object);

        result.Id.Should().Be(9);
        result.Code.Should().Be("ABC");
    }

    [Fact]
    public void ModuleInitializer_ShouldAutoRegisterGeneratedMappersInRegistry()
    {
        ValueSqlMapperRegistry<SampleDto>.TryGetFastMapper(out var sampleMapper).Should().BeTrue();
        sampleMapper.Should().NotBeNull();

        ValueSqlMapperRegistry<PositionalRecordDto>.TryGetFastMapper(out var recordMapper).Should().BeTrue();
        recordMapper.Should().NotBeNull();

        ValueSqlMapperRegistry<ReadOnlyStructDto>.TryGetFastMapper(out var structMapper).Should().BeTrue();
        structMapper.Should().NotBeNull();

        ValueSqlMapperRegistry<NestedContainer.InnerItem>.TryGetFastMapper(out var nestedMapper).Should().BeTrue();
        nestedMapper.Should().NotBeNull();
    }
}
