using System;
using System.Data;
using AwesomeAssertions;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public class SampleDtoMapperTests
{
    [Fact]
    public void Map_ShouldMapAllProperties_WhenAllValuesPresent()
    {
        // Arrange
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        const int expectedId = 42;
        const string expectedName = "Test Name";
        const string expectedDesc = "Test Description";
        const decimal expectedPrice = 99.99m;
        const bool expectedIsActive = true;
        var expectedCreatedAt = new DateTime(2024, 1, 15, 10, 30, 0, DateTimeKind.Utc);
        var expectedExternalId = Guid.NewGuid();

        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(expectedId);
        reader.Setup(r => r.GetString(1)).Returns(expectedName);
        reader.Setup(r => r.GetString(2)).Returns(expectedDesc);
        reader.Setup(r => r.GetDecimal(3)).Returns(expectedPrice);
        reader.Setup(r => r.GetBoolean(4)).Returns(expectedIsActive);
        reader.Setup(r => r.GetDateTime(5)).Returns(expectedCreatedAt);
        reader.Setup(r => r.GetGuid(6)).Returns(expectedExternalId);

        var mapper = default(SampleDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Id.Should().Be(expectedId);
        result.Name.Should().Be(expectedName);
        result.Desc.Should().Be(expectedDesc);
        result.Price.Should().Be(expectedPrice);
        result.IsActive.Should().Be(expectedIsActive);
        result.CreatedAt.Should().Be(expectedCreatedAt);
        result.ExternalId.Should().Be(expectedExternalId);
    }

    [Fact]
    public void Map_ShouldHandleNullValues_ForNullableProperties()
    {
        // Arrange
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(0)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(1)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(2)).Returns(value: true);
        reader.Setup(r => r.IsDBNull(3)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(4)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(5)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(6)).Returns(value: true);

        reader.Setup(r => r.GetInt32(0)).Returns(1);
        reader.Setup(r => r.GetString(1)).Returns("Name");
        reader.Setup(r => r.GetDecimal(3)).Returns(10m);
        reader.Setup(r => r.GetBoolean(4)).Returns(value: false);
        reader.Setup(r => r.GetDateTime(5)).Returns(new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        var mapper = default(SampleDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Desc.Should().BeNull();
        result.ExternalId.Should().BeNull();
    }
}
