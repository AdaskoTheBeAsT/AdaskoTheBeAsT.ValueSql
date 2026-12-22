namespace AdaskoTheBeAsT.ValueSql.SqlServer;

internal readonly struct SqlServerTvpTypeSpec(
    string dataReaderFieldType,
    string sqlDbType,
    string recordSetter,
    SqlServerTvpValueKind valueKind = SqlServerTvpValueKind.Standard,
    bool isEnumUnderlying = false)
{
    public string DataReaderFieldType { get; } = dataReaderFieldType;

    public string SqlDbType { get; } = sqlDbType;

    public string RecordSetter { get; } = recordSetter;

    public SqlServerTvpValueKind ValueKind { get; } = valueKind;

    public bool IsEnumUnderlying { get; } = isEnumUnderlying;
}
