namespace AdaskoTheBeAsT.ValueSql.SourceGenerator;

public sealed record PropertyColumnInfo
{
#pragma warning disable S107 // Flat cacheable incremental-generator model preserves public constructor contract
    public PropertyColumnInfo(
        string propertyName,
        string propertyType,
        string columnName,
        int? ordinal,
        bool isNullable,
        int length = -2,
        byte precision = 18,
        byte scale = 4,
        string? sqlType = null,
        byte dateTimePrecision = 7,
        bool isEnum = false,
        string? enumUnderlyingType = null,
        bool deduplicate = false,
        bool isConstructorParameter = false)
#pragma warning restore S107
    {
        PropertyName = propertyName;
        PropertyType = propertyType;
        ColumnName = columnName;
        Ordinal = ordinal;
        IsNullable = isNullable;
        Length = length;
        Precision = precision;
        Scale = scale;
        SqlType = sqlType;
        DateTimePrecision = dateTimePrecision;
        IsEnum = isEnum;
        EnumUnderlyingType = enumUnderlyingType;
        Deduplicate = deduplicate;
        IsConstructorParameter = isConstructorParameter;
    }

    public string PropertyName { get; }

    public string PropertyType { get; }

    public string ColumnName { get; }

    public int? Ordinal { get; }

    public bool IsNullable { get; }

    /// <summary>
    /// Gets the maximum length for string/binary columns. -1 = MAX, -2 = default.
    /// </summary>
    public int Length { get; }

    /// <summary>
    /// Gets the precision for decimal columns.
    /// </summary>
    public byte Precision { get; }

    /// <summary>
    /// Gets the scale for decimal columns.
    /// </summary>
    public byte Scale { get; }

    /// <summary>
    /// Gets the explicit SQL type override (e.g., "date", "varchar").
    /// </summary>
    public string? SqlType { get; }

    /// <summary>
    /// Gets the precision for datetime2, datetimeoffset, time columns (0-7).
    /// </summary>
    public byte DateTimePrecision { get; }

    /// <summary>
    /// Gets a value indicating whether the property type (or the underlying type of a nullable) is an enum.
    /// </summary>
    public bool IsEnum { get; }

    /// <summary>
    /// Gets the enum underlying type display name (e.g. "int") when <see cref="IsEnum"/> is true.
    /// </summary>
    public string? EnumUnderlyingType { get; }

    /// <summary>
    /// Gets a value indicating whether repeated string values for this column should be deduplicated
    /// via <c>ValueSqlStringCache</c>.
    /// </summary>
    public bool Deduplicate { get; }

    /// <summary>
    /// Gets a value indicating whether this property is passed via the target type's positional constructor
    /// rather than an object initializer assignment.
    /// </summary>
    public bool IsConstructorParameter { get; }
}
