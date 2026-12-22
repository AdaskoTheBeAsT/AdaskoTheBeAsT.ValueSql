namespace AdaskoTheBeAsT.ValueSql.Attributes;

/// <summary>
/// Specifies how Table-Valued Parameter mapping code should be generated.
/// </summary>
public enum TvpGenerationMode
{
    /// <summary>
    /// Generate IEnumerable&lt;SqlDataRecord&gt; - fastest approach, recommended for most scenarios.
    /// Uses SqlMetaData for column definitions and streams records without buffering.
    /// Best for: Table-valued parameters.
    /// </summary>
    SqlDataRecord = 0,

    /// <summary>
    /// Generate a streaming DbDataReader over the collection.
    /// Best for: SqlBulkCopy and other consumers of IDataReader.
    /// Avoid it for table-valued parameters: SqlClient allocates an 8 KB buffer for every string and binary cell.
    /// </summary>
    DbDataReader = 1,

    /// <summary>
    /// Generate both SqlDataRecord and DbDataReader implementations.
    /// Useful when you need flexibility for different consumers.
    /// </summary>
    Both = 2,
}
