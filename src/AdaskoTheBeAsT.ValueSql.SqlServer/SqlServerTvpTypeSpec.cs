namespace AdaskoTheBeAsT.ValueSql.SqlServer;

internal readonly struct SqlServerTvpTypeSpec
{
    public SqlServerTvpTypeSpec(
        string dataReaderFieldType,
        string sqlDbType,
        string recordSetter,
        SqlServerTvpValueKind valueKind = SqlServerTvpValueKind.Standard,
        bool isEnumUnderlying = false)
    {
        DataReaderFieldType = dataReaderFieldType;
        SqlDbType = sqlDbType;
        RecordSetter = recordSetter;
        ValueKind = valueKind;
        IsEnumUnderlying = isEnumUnderlying;
    }

    public string DataReaderFieldType { get; }

    public string SqlDbType { get; }

    public string RecordSetter { get; }

    public SqlServerTvpValueKind ValueKind { get; }

    public bool IsEnumUnderlying { get; }
}
