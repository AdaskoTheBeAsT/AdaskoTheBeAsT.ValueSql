using System;
using System.Data;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AwesomeAssertions;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

public sealed class ThrowHelpersTests
{
    private const string ColumnName = "Price";

    [Fact]
    public void ThrowReaderClosed_ShouldThrowInvalidOperation()
    {
        var act = static () => ThrowHelpers.ThrowReaderClosed();

        act.Should().Throw<InvalidOperationException>().WithMessage("DataReader has been closed.");
    }

    [Fact]
    public void ThrowColumnNotFound_ShouldNameTheColumn()
    {
        var act = static () => ThrowHelpers.ThrowColumnNotFound(ColumnName);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("columnName")
            .WithMessage("Column 'Price' not found in result set.*");
    }

    [Fact]
    public void ThrowOrdinalOutOfRange_ShouldReportOrdinalAndColumnCount()
    {
        var act = static () => ThrowHelpers.ThrowOrdinalOutOfRange(ordinal: 5, columnCount: 3);

        act.Should().Throw<ArgumentOutOfRangeException>()
            .WithMessage("Ordinal 5 is out of range. Column count: 3*")
            .Which.ActualValue.Should().Be(5);
    }

    [Fact]
    public void ThrowNullValue_ShouldNameTheColumn()
    {
        var act = static () => ThrowHelpers.ThrowNullValue(ColumnName);

        act.Should().Throw<InvalidCastException>().WithMessage("Column 'Price' contains a null value.");
    }

    [Fact]
    public void ThrowTypeMismatch_ShouldReportBothTypes()
    {
        var act = static () => ThrowHelpers.ThrowTypeMismatch(ColumnName, typeof(int), typeof(string));

        act.Should().Throw<InvalidCastException>()
            .WithMessage("Column 'Price' type mismatch. Expected: Int32, Actual: String");
    }

    [Fact]
    public void ThrowBufferTooSmall_ShouldReportSizes()
    {
        var act = static () => ThrowHelpers.ThrowBufferTooSmall(required: 10, actual: 4);

        act.Should().Throw<ArgumentException>()
            .WithParameterName("actual")
            .WithMessage("Buffer too small. Required: 10, Actual: 4*");
    }

    [Fact]
    public void ThrowAndReturn_ShouldThrowTheGivenException()
    {
        var exception = new TimeoutException("expected");
        var act = () => ThrowHelpers.ThrowAndReturn<int>(exception);

        act.Should().Throw<TimeoutException>().Which.Should().BeSameAs(exception);
    }

    [Theory]
    [InlineData(ConnectionState.Closed)]
    [InlineData(ConnectionState.Broken)]
    public void ValidateConnectionOpen_ShouldThrow_WhenConnectionIsNotOpen(ConnectionState state)
    {
        var act = () => ThrowHelpers.ValidateConnectionOpen(state);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("Connection must be open before executing a command.");
    }

    [Fact]
    public void ValidateConnectionOpen_ShouldNotThrow_WhenConnectionIsOpen()
    {
        var act = static () => ThrowHelpers.ValidateConnectionOpen(ConnectionState.Open);

        act.Should().NotThrow();
    }

    [Fact]
    public void ValidateNotNull_ShouldThrow_OnlyForNull()
    {
        var valid = static () => ThrowHelpers.ValidateNotNull(string.Empty, ColumnName);
        var invalid = static () => ThrowHelpers.ValidateNotNull<string>(value: null, ColumnName);

        valid.Should().NotThrow();
        invalid.Should().Throw<ArgumentNullException>().WithParameterName(ColumnName);
    }
}
