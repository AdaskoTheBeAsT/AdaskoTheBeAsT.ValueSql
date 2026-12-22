namespace AdaskoTheBeAsT.ValueSql.SqlServer;

internal readonly struct SqlServerMapperTypeSpec(
    string clrTypeName,
    string? readerMethod,
    string fastMethod,
    string? nullableFastMethod,
    bool isEnumNullableSupported = false)
{
    public string ClrTypeName { get; } = clrTypeName;

    public string? ReaderMethod { get; } = readerMethod;

    public string FastMethod { get; } = fastMethod;

    public string? NullableFastMethod { get; } = nullableFastMethod;

    public bool IsEnumNullableSupported { get; } = isEnumNullableSupported;
}
