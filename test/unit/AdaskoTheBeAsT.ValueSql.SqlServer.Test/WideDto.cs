using System;
using AdaskoTheBeAsT.ValueSql.Attributes;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

/// <summary>
/// Exercises every generator type mapping beyond the basic scalars: enums (incl. non-int
/// underlying type and nullable), byte arrays, DateTimeOffset, TimeSpan, DateOnly, TimeOnly
/// and nullable value types. Compiling this project validates the generated mapper code.
/// </summary>
[ValueSqlMapper]
public sealed class WideDto
{
    public int Id { get; set; }

    public WideStatus Status { get; set; }

    public WideLevel? Level { get; set; }

#pragma warning disable CA1819 // test DTO intentionally maps a binary column to byte[]
    public byte[] Payload { get; set; } = Array.Empty<byte>();

    public byte[]? OptionalPayload { get; set; }
#pragma warning restore CA1819

    public DateTimeOffset OccurredAt { get; set; }

    public DateTimeOffset? ClosedAt { get; set; }

    public TimeSpan Duration { get; set; }

    public DateOnly BirthDate { get; set; }

    public TimeOnly AlarmTime { get; set; }

    public int? Score { get; set; }
}
