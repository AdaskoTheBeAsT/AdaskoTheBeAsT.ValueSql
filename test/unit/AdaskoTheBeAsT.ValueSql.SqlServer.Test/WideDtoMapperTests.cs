using System;
using System.Data;
using AwesomeAssertions;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public class WideDtoMapperTests
{
    [Fact]
    public void Map_ShouldReadAllExtendedTypes_WhenValuesPresent()
    {
        // Arrange
        var occurredAt = new DateTimeOffset(2026, 6, 1, 10, 30, 0, TimeSpan.FromHours(2));
        var closedAt = new DateTimeOffset(2026, 6, 2, 8, 0, 0, TimeSpan.Zero);
        var duration = TimeSpan.FromMinutes(90);
        var birthDate = new DateTime(1990, 5, 17, 0, 0, 0, DateTimeKind.Unspecified);
        var alarmTime = new TimeSpan(6, 45, 0);
        var payload = new byte[] { 1, 2, 3 };
        var optionalPayload = new byte[] { 9, 8 };

        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(11);
        reader.Setup(r => r.GetInt32(1)).Returns((int)WideStatus.Closed);
        reader.Setup(r => r.GetInt16(2)).Returns((short)WideLevel.High);
        reader.Setup(r => r.GetValue(3)).Returns(payload);
        reader.Setup(r => r.GetValue(4)).Returns(optionalPayload);
        reader.Setup(r => r.GetValue(5)).Returns(occurredAt);
        reader.Setup(r => r.GetValue(6)).Returns(closedAt);
        reader.Setup(r => r.GetValue(7)).Returns(duration);
        reader.Setup(r => r.GetDateTime(8)).Returns(birthDate);
        reader.Setup(r => r.GetValue(9)).Returns(alarmTime);
        reader.Setup(r => r.GetInt32(10)).Returns(42);

        var mapper = default(WideDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Id.Should().Be(11);
        result.Status.Should().Be(WideStatus.Closed);
        result.Level.Should().Be(WideLevel.High);
        result.Payload.Should().BeEquivalentTo(payload);
        result.OptionalPayload.Should().BeEquivalentTo(optionalPayload);
        result.OccurredAt.Should().Be(occurredAt);
        result.ClosedAt.Should().Be(closedAt);
        result.Duration.Should().Be(duration);
        result.BirthDate.Should().Be(DateOnly.FromDateTime(birthDate));
        result.AlarmTime.Should().Be(TimeOnly.FromTimeSpan(alarmTime));
        result.Score.Should().Be(42);
    }

    [Fact]
    public void Map_ShouldReturnNulls_ForNullableColumns_WhenDbNull()
    {
        // Arrange
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.IsDBNull(2)).Returns(value: true);
        reader.Setup(r => r.IsDBNull(4)).Returns(value: true);
        reader.Setup(r => r.IsDBNull(6)).Returns(value: true);
        reader.Setup(r => r.IsDBNull(10)).Returns(value: true);
        reader.Setup(r => r.GetInt32(0)).Returns(1);
        reader.Setup(r => r.GetInt32(1)).Returns((int)WideStatus.Active);
        reader.Setup(r => r.GetValue(3)).Returns(Array.Empty<byte>());
        reader.Setup(r => r.GetValue(5)).Returns(DateTimeOffset.UnixEpoch);
        reader.Setup(r => r.GetValue(7)).Returns(TimeSpan.Zero);
        reader.Setup(r => r.GetDateTime(8)).Returns(new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Unspecified));
        reader.Setup(r => r.GetValue(9)).Returns(TimeSpan.Zero);

        var mapper = default(WideDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Status.Should().Be(WideStatus.Active);
        result.Level.Should().BeNull();
        result.OptionalPayload.Should().BeNull();
        result.ClosedAt.Should().BeNull();
        result.Score.Should().BeNull();
    }

    [Fact]
    public void GeneratedMapper_ShouldExposeFastPathsForExtendedTypes()
    {
        // Compile-time validation: MapFast/MapWithOrdinals for the extended types must exist and compile.
        var mapper = default(WideDtoMapper);

        Func<Microsoft.Data.SqlClient.SqlDataReader, WideDto> mapFast = mapper.MapFast;

        mapFast.Should().NotBeNull();
        typeof(WideDtoMapper.Ordinals).IsValueType.Should().BeTrue();
    }
}
