using System.Runtime.InteropServices;
using AdaskoTheBeAsT.ValueSql.Runtime;

namespace AdaskoTheBeAsT.ValueSql.SqlServer.IntegrationTest;

[StructLayout(LayoutKind.Auto)]
public struct PersonIdSumVisitor : IValueSqlRowVisitor<Person>
{
    public int Sum;

    public int Count;

    public void Visit(in Person row)
    {
        Sum += row.Id;
        Count++;
    }
}
