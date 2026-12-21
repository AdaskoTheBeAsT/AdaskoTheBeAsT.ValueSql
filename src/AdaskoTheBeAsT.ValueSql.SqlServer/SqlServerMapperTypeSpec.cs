namespace AdaskoTheBeAsT.ValueSql.SqlServer;

internal readonly struct SqlServerMapperTypeSpec
{
    public SqlServerMapperTypeSpec(
        string clrTypeName,
        string? readerMethod,
        string fastMethod,
        string? nullableFastMethod,
        bool isEnumNullableSupported = false)
    {
        ClrTypeName = clrTypeName;
        ReaderMethod = readerMethod;
        FastMethod = fastMethod;
        NullableFastMethod = nullableFastMethod;
        IsEnumNullableSupported = isEnumNullableSupported;
    }

    public string ClrTypeName { get; }

    public string? ReaderMethod { get; }

    public string FastMethod { get; }

    public string? NullableFastMethod { get; }

    public bool IsEnumNullableSupported { get; }
}
