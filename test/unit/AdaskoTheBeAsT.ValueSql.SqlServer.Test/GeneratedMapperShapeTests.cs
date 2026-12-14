using System;
using AwesomeAssertions;
using Microsoft.Data.SqlClient;
using Xunit;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.Test;

/// <summary>
/// Compile-time validation that the generated mapper exposes the per-reader <c>Ordinals</c> struct
/// and both <c>MapFast</c> and <c>MapWithOrdinals</c>. The previous process-global ordinal cache
/// (<c>CacheOrdinals</c>/<c>ResetOrdinals</c>/<c>MapWithCachedOrdinals</c>) no longer exists, so this
/// file would fail to compile if it referenced it.
/// </summary>
public class GeneratedMapperShapeTests
{
    private delegate SampleDto MapWithOrdinalsDelegate(SqlDataReader reader, in SampleDtoMapper.Ordinals ordinals);

    [Fact]
    public void GeneratedMapper_ShouldExposePerReaderOrdinalsStruct()
    {
        typeof(SampleDtoMapper.Ordinals).IsValueType.Should().BeTrue();
    }

    [Fact]
    public void GeneratedMapper_ShouldExposeFastAndOrdinalMappingMethods()
    {
        var mapper = default(SampleDtoMapper);

        Func<SqlDataReader, SampleDto> mapFast = mapper.MapFast;
        MapWithOrdinalsDelegate mapWithOrdinals = mapper.MapWithOrdinals;

        mapFast.Should().NotBeNull();
        mapWithOrdinals.Should().NotBeNull();
    }
}
