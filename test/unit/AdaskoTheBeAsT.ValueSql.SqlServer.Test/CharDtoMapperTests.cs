using System.Data;
using AwesomeAssertions;
using Moq;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public class CharDtoMapperTests
{
    [Fact]
    public void Map_ShouldReadChar_ViaGetString_WhenValuePresent()
    {
        // Arrange - SqlDataReader.GetChar is unsupported, so generated code reads char via GetString[0].
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(It.IsAny<int>())).Returns(value: false);
        reader.Setup(r => r.GetInt32(0)).Returns(7);
        reader.Setup(r => r.GetString(1)).Returns("A");
        reader.Setup(r => r.GetString(2)).Returns("Y");

        var mapper = default(CharDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Id.Should().Be(7);
        result.Grade.Should().Be('A');
        result.Flag.Should().Be('Y');
    }

    [Fact]
    public void Map_ShouldReturnNullChar_ForNullableColumn_WhenDbNull()
    {
        // Arrange
        var reader = new Mock<IDataReader>(MockBehavior.Strict);
        reader.Setup(r => r.IsDBNull(0)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(1)).Returns(value: false);
        reader.Setup(r => r.IsDBNull(2)).Returns(value: true);
        reader.Setup(r => r.GetInt32(0)).Returns(1);
        reader.Setup(r => r.GetString(1)).Returns("B");

        var mapper = default(CharDtoMapper);

        // Act
        var result = mapper.Map(reader.Object);

        // Assert
        result.Grade.Should().Be('B');
        result.Flag.Should().BeNull();
    }
}
