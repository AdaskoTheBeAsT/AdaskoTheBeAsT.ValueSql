using System;
using System.Collections.Generic;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Entities;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Order;

namespace AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;

[MemoryDiagnoser]
[Orderer(SummaryOrderPolicy.FastestToSlowest)]
public class RuntimeMicroBenchmarks
{
    private const int RowCount = 1000;

    private List<Product> _productList = [];
    private Product[] _productArray = [];
    private IEnumerable<Product> _productEnumerable = [];
    private char[][] _categoryChars = [];
    private ArrayBuffer<ProductStruct> _arrayBuffer = new(0);

    [GlobalSetup]
    public void Setup()
    {
        _productList = SampleProducts.Create(RowCount);
        _categoryChars = [.. _productList.Select(static p => p.Category.ToCharArray())];
        _productArray = [.. _productList];
        _productEnumerable = _productList.Select(static p => p);
        _arrayBuffer = new ArrayBuffer<ProductStruct>(RowCount);
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _arrayBuffer.Dispose();
    }

    [Benchmark(Description = "StringCache GetOrAdd(Span) x1K")]
    public int StringCache_Span_1K()
    {
        using var cache = new ValueSqlStringCache();
        var len = 0;
        for (var i = 0; i < _categoryChars.Length; i++)
        {
            len += cache.GetOrAdd(_categoryChars[i]).Length;
        }

        return len;
    }

    [Benchmark(Description = "New string(Span) baseline x1K")]
    public int NewString_Span_1K()
    {
        var len = 0;
        for (var i = 0; i < _categoryChars.Length; i++)
        {
            len += new string(_categoryChars[i]).Length;
        }

        return len;
    }

    [Benchmark(Description = "ArrayBuffer<ProductStruct> Reset+Fill x1K")]
    public int ArrayBuffer_Reuse_1K()
    {
        _arrayBuffer.Reset();
        var now = DateTime.UtcNow;
        for (var i = 0; i < RowCount; i++)
        {
            _arrayBuffer.Add(new ProductStruct(i, "Name", null, 10m, 1, "Electronics", true, now, null, Guid.Empty));
        }

        return _arrayBuffer.Count;
    }

    [Benchmark(Description = "List<ProductStruct> Alloc+Fill x1K")]
    public int List_Alloc_1K()
    {
        var list = new List<ProductStruct>(RowCount);
        var now = DateTime.UtcNow;
        for (var i = 0; i < RowCount; i++)
        {
            list.Add(new ProductStruct(i, "Name", null, 10m, 1, "Electronics", true, now, null, Guid.Empty));
        }

        return list.Count;
    }

    [Benchmark(Description = "TVP ToSqlDataRecords(List<T>) x1K")]
    public int Tvp_SqlDataRecords_List_1K()
    {
        var mapper = default(ProductTvpMapper);
        var sum = 0;
        foreach (var rec in mapper.ToSqlDataRecords(_productList))
        {
            sum += rec.GetInt32(0);
        }

        return sum;
    }

    [Benchmark(Description = "TVP ToSqlDataRecords(T[]) x1K")]
    public int Tvp_SqlDataRecords_Array_1K()
    {
        var mapper = default(ProductTvpMapper);
        var sum = 0;
        foreach (var rec in mapper.ToSqlDataRecords(_productArray))
        {
            sum += rec.GetInt32(0);
        }

        return sum;
    }

    [Benchmark(Description = "TVP ToSqlDataRecords(IEnumerable<T>) x1K")]
    public int Tvp_SqlDataRecords_Enumerable_1K()
    {
        var mapper = default(ProductTvpMapper);
        var sum = 0;
        foreach (var rec in mapper.ToSqlDataRecords(_productEnumerable))
        {
            sum += rec.GetInt32(0);
        }

        return sum;
    }

    [Benchmark(Description = "TVP ToDataReader(List<T>) x1K")]
    public int Tvp_DataReader_List_1K()
    {
        var mapper = default(ProductTvpMapper);
        using var reader = mapper.ToDataReader(_productList);
        var sum = 0;
        while (reader.Read())
        {
            sum += reader.GetInt32(0);
        }

        return sum;
    }
}
