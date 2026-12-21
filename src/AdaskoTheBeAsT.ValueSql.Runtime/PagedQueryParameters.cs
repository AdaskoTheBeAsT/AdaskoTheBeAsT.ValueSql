namespace AdaskoTheBeAsT.ValueSql.Runtime;

internal readonly struct PagedQueryParameters
{
    public PagedQueryParameters(int estimatedPageSize)
    {
        AddPagingParameters = false;
        Skip = 0;
        Take = 0;
        EstimatedPageSize = estimatedPageSize;
    }

    public PagedQueryParameters(int skip, int take)
    {
        AddPagingParameters = true;
        Skip = skip;
        Take = take;
        EstimatedPageSize = take;
    }

    public bool AddPagingParameters { get; }

    public int Skip { get; }

    public int Take { get; }

    public int EstimatedPageSize { get; }
}
