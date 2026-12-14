namespace AdaskoTheBeAsT.ValueSql.Runtime;

/// <summary>
/// Zero-allocation struct visitor interface for processing mapped rows directly
/// without allocating a collection or delegate.
/// </summary>
/// <typeparam name="T">The mapped row type.</typeparam>
public interface IValueSqlRowVisitor<T>
{
    /// <summary>
    /// Processes a single mapped row.
    /// </summary>
    /// <param name="row">A read-only reference to the mapped row.</param>
    void Visit(in T row);
}
