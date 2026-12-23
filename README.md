![AdaskoTheBeAsT.ValueSql Logo](Logo.png)

# AdaskoTheBeAsT.ValueSql

[![Build Status](https://img.shields.io/badge/build-passing-brightgreen)](https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.ValueSql)
[![NuGet](https://img.shields.io/badge/nuget-v0.2.0-blue)](https://www.nuget.org/packages/AdaskoTheBeAsT.ValueSql.SqlServer)
[![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-purple)](https://dotnet.microsoft.com/)

**High-performance, AOT-compatible, source-generated data access library for .NET 10 and .NET 11, with consistently lower allocations than Dapper and EF Core.**

ValueSql generates optimized mapping, Table-Valued Parameter (TVP), and `MERGE` code at compile time via Roslyn source generators, eliminating reflection and minimizing GC pressure. On `.NET 11`, `AdaskoTheBeAsT.ValueSql.Runtime` is compiled with `runtime-async=on` to reduce async state-machine overhead.

---

## Performance

### Benchmark Environment

| Component | Specification |
|-----------|---------------|
| **CPU** | Intel Core i9-13980HX (24 cores / 32 threads, pinned to the P-cores with `Affinity = 0xFFFF`) |
| **RAM** | 128 GB |
| **OS** | Windows 11 Pro (Build 26300); the `--write` suite ran in an Ubuntu 26.04 container |
| **Runtimes** | .NET 10.0.16 and .NET 11.0.1 (`runtime-async=on`), X64 RyuJIT `x86-64-v3` |
| **Driver & DB** | `Microsoft.Data.SqlClient 8.0.0`, SQL Server 2025 (Testcontainers, 100,000 rows) |
| **Harness** | BenchmarkDotNet `v0.16.0-preview.2` (`ShortRun`, `WarmupCount=3`, `IterationCount=8`) |

The best value of each group is bold. Time differences below about 10% are noise: in repeated .NET 10 runs of the first suite, the order of the 1,000-row methods changed every time. Allocations are stable between runs.

### Reading Rows (`--quick`)

| Method | .NET 10 Mean | .NET 10 Alloc | .NET 11 Mean | .NET 11 Alloc |
|---|---:|---:|---:|---:|
| **1 row** | | | | |
| ValueSql Sync (`QueryFirstOrDefaultSync`) | **347.9 us** | **4.32 KB** | 349.4 us | **4.32 KB** |
| ValueSql Async (`QueryFirstOrDefaultAsync`) | 363.5 us | 5.93 KB | 370.9 us | 5.72 KB |
| ValueSql `ReadAllWithOrdinalsSync` | 384.9 us | 4.38 KB | **347.8 us** | 4.38 KB |
| Dapper | 365.4 us | 6.48 KB | 362.0 us | 6.39 KB |
| EF Core (`AsNoTracking`) | 507.7 us | 74.70 KB | 478.0 us | 74.54 KB |
| **100 rows** | | | | |
| ValueSql `ReadAllSync` | **515.3 us** | **30.04 KB** | **505.3 us** | **30.04 KB** |
| ValueSql `ReadAllAsync` | 522.3 us | 31.57 KB | 537.4 us | 31.43 KB |
| Dapper | 538.1 us | 48.36 KB | 547.4 us | 48.27 KB |
| EF Core (`AsNoTracking`) | 732.5 us | 134.35 KB | 720.4 us | 134.16 KB |
| **1,000 rows** | | | | |
| ValueSql struct, `ReadAllInto(Span<T>)` | **935.8 us** | **142.19 KB** | 930.0 us | **142.19 KB** |
| ValueSql struct, reused `ArrayBuffer<T>` | 943.6 us | **142.19 KB** | 947.5 us | **142.19 KB** |
| ValueSql struct, `ForEachSync` visitor | 946.2 us | **142.19 KB** | 945.1 us | **142.19 KB** |
| ValueSql struct, `ReadAllSync` (`List<ProductStruct>`) | 979.8 us | 235.99 KB | 976.7 us | 236.00 KB |
| ValueSql class, `ReadAllSync` | 960.2 us | 259.43 KB | 945.2 us | 259.43 KB |
| ValueSql class, `ReadAllWithOrdinalsSync` | 943.5 us | 259.43 KB | **925.4 us** | 259.43 KB |
| ValueSql class, `[ValueSqlColumn(Deduplicate = true)]` | 973.7 us | 259.41 KB | 930.3 us | 259.45 KB |
| ValueSql class, `ReadAllAsync` | 1,025.3 us | 260.96 KB | 942.3 us | 260.82 KB |
| ValueSql class, `ReadAllBufferedAsync` | 988.0 us | 260.96 KB | 932.4 us | 260.82 KB |
| Dapper | 1,044.8 us | 420.05 KB | 941.6 us | 419.95 KB |
| EF Core (`AsNoTracking`) | 1,424.8 us | 686.72 KB | 1,424.3 us | 686.22 KB |

**Compared with Dapper and EF Core:**
- **1 row:** `QueryFirstOrDefaultSync` allocates **32-33% less memory than Dapper** and **94% less than EF Core**. It takes about as long as Dapper and 27-31% less time than EF Core.
- **100 rows:** ValueSql allocates **35-38% less memory than Dapper** and **77-78% less than EF Core**.
- **1,000 rows, class:** 259-261 KB, **38% less memory than Dapper** and **62% less than EF Core**.
- **1,000 rows, struct:** `ReadAllInto(Span<T>)`, a reused `ArrayBuffer<T>` and `ForEachSync` allocate nothing for the rows themselves. The remaining 142.19 KB are the strings and `SqlClient`. That is **66% less memory than Dapper** and **79% less than EF Core**.
- **Speed:** against a local SQL Server, most of the time is spent on the query and the network. ValueSql and Dapper are therefore equally fast here within the noise. EF Core needs about 40-55% more time than ValueSql for 1,000 rows.

### Sending 1,000 Rows (`--write`)

Each row has ten columns, three of them strings. The `SqlBulkCopy` timings include a `TRUNCATE TABLE`.

| Method | .NET 10 Mean | .NET 10 Alloc | .NET 11 Mean | .NET 11 Alloc |
|---|---:|---:|---:|---:|
| **Table-valued parameter** | | | | |
| `AddTableValuedParameter` (`SqlDataRecord`) | **2.250 ms** | **158.23 KB** | **2.205 ms** | **158.30 KB** |
| `DataTable` | 3.162 ms | 733.73 KB | 3.168 ms | 733.79 KB |
| `ToDataReader` | 4.859 ms | 20,897.41 KB | 4.539 ms | 20,897.48 KB |
| **`SqlBulkCopy`** | | | | |
| `ToDataReader` | **6.162 ms** | **204.83 KB** | **6.080 ms** | **205.08 KB** |
| `DataTable` | 6.952 ms | 1,020.66 KB | 6.656 ms | 1,020.90 KB |

- **Table-valued parameters:** `AddTableValuedParameter` allocates **78% less memory than a `DataTable`** and is about 30% faster. A `DbDataReader` as TVP value allocates 132 times as much memory, because `SqlClient` creates an 8 KB buffer for every string cell.
- **`SqlBulkCopy`:** `ToDataReader` allocates **80% less memory than a `DataTable`**.

This suite ran in a Linux container next to SQL Server. On the Windows host, the port forwarding of Docker Desktop delayed these multi-packet requests by about 40 ms, which hid the real difference. Allocations measured on Windows were within 1 KB of this table.

### Large Values (`--lob`)

| Method | .NET 10 Mean | .NET 10 Alloc | .NET 11 Mean | .NET 11 Alloc |
|---|---:|---:|---:|---:|
| **`varbinary(max)`, 200 rows x 4 KB** | | | | |
| `GetBytesFast` | **1.761 ms** | **811.05 KB** | **1.764 ms** | **811.05 KB** |
| `GetFieldValue<byte[]>` (plain `SqlClient`) | 2.070 ms | 1,615.73 KB | 1.856 ms | 1,615.74 KB |
| **`varbinary(max)`, 20 rows x 200 KB** | | | | |
| `GetBinaryAsRentedBytes`, `SequentialAccess` | **6.560 ms** | **1.67 KB** | **6.743 ms** | **1.67 KB** |
| `GetBinaryAsStream`, `SequentialAccess` | 7.059 ms | 9.80 KB | 9.161 ms | 9.80 KB |
| `GetBytesFast` | 9.566 ms | 4,003.19 KB | 8.282 ms | 4,003.00 KB |
| `GetBinaryAsRentedBytes`, buffered | 9.555 ms | 4,003.31 KB | 9.820 ms | 4,003.24 KB |
| `GetBinaryAsStream`, buffered | 9.363 ms | 4,009.39 KB | 10.316 ms | 4,009.52 KB |
| `GetFieldValue<byte[]>` (plain `SqlClient`) | 11.126 ms | 8,004.81 KB | 9.586 ms | 8,003.49 KB |
| **Async `nvarchar(max)`, 1 row x 5 MB** | | | | |
| `ReadAsync` + `GetString`, `SequentialAccess` | **9.251 ms** | **5,123.42 KB** | **11.074 ms** | **5,123.25 KB** |
| `ReadAsync` + `GetString`, buffered | 945.978 ms | 5.14 GB | 948.040 ms | 5.14 GB |

- **`GetBytesFast`** allocates each value once, half of what `GetFieldValue<byte[]>` needs.
- **`SequentialAccess`** lets `GetBinaryAsRentedBytes` and `GetBinaryAsStream` read 4 MB of data with less than 10 KB of allocations.
- **Async reads of large values without `SequentialAccess`** are very expensive in `SqlClient`: 85-100 times slower here, with 5.14 GB of allocations for one 5 MB value. `ValueSqlOptions.Default` uses `SequentialAccess`.

### Runtime Micro-Benchmarks (`--micro`, 1,000 items per operation, no database)

| Method | .NET 10 Mean | .NET 10 Alloc | .NET 11 Mean | .NET 11 Alloc |
|---|---:|---:|---:|---:|
| **Repeated string values** | | | | |
| `ValueSqlStringCache.GetOrAdd(Span)` | **2,847.3 ns** | **376 B** | **2,646.3 ns** | **376 B** |
| `new string(Span)` | 5,962.0 ns | 37,600 B | 4,918.0 ns | 37,600 B |
| **Struct row container** | | | | |
| Reused `ArrayBuffer<ProductStruct>` | **3,990.2 ns** | **0 B** | **3,714.3 ns** | **0 B** |
| New `List<ProductStruct>` | 64,894.7 ns | 96,081 B | 62,507.7 ns | 96,078 B |
| **Iterating the TVP adapters, nothing is sent** | | | | |
| `ToDataReader(List<T>)` | **475.2 ns** | **0 B** | **474.2 ns** | **0 B** |
| `ToSqlDataRecords(List<T>)` | 35,259.7 ns | 42,144 B | 34,916.1 ns | 42,144 B |
| `ToSqlDataRecords(T[])` | 35,220.7 ns | 42,136 B | 34,157.1 ns | 42,136 B |
| `ToSqlDataRecords(IEnumerable<T>)` | 36,977.7 ns | 42,216 B | 36,692.0 ns | 42,216 B |

- **`ValueSqlStringCache`** is about twice as fast as creating the strings again and allocates 99% less memory.
- **`ArrayBuffer<T>`** is 16-17 times faster than a new list and keeps the 96,000-byte array off the large object heap.

### Comparison vs. Previous ValueSql Versions

Measured on the same machine against two saved baselines (**v0.4.0/v1.0**, Dec 2025 on .NET 10.0.1 / SQL Server 2022, and **pre-refactor**, Jun 2026 on .NET 10.0.9). Dapper ran in every suite as a control group:

| Scenario | Dec 2025 | Jun 2026 | New .NET 10 | New .NET 11 | Memory change |
|---|---:|---:|---:|---:|---|
| **1 row, async** | 537.4 us / 5.99 KB | 711.7 us / 16.41 KB | 363.5 us / 5.93 KB | 370.9 us / 5.72 KB | -1% to -5% vs. Dec, **-64% to -65% vs. Jun** |
| **1 row, sync** | *(n/a)* | *(n/a)* | 347.9 us / 4.32 KB | 349.4 us / 4.32 KB | **-28%** vs. the previous async method |
| **100 rows, async** | 1,068.1 us / 43.66 KB | 1,087.9 us / 73.28 KB | 522.3 us / 31.57 KB | 537.4 us / 31.43 KB | **-28% vs. Dec, -57% vs. Jun** |
| **100 rows, sync** | 3,748.3 us / 29.83 KB | 1,120.2 us / 34.38 KB | 515.3 us / 30.04 KB | 505.3 us / 30.04 KB | Same as Dec, **-13% vs. Jun** |
| **1K rows, async** | 3,378.4 us / 414.41 KB | 3,385.2 us / 575.46 KB | 1,025.3 us / 260.96 KB | 942.3 us / 260.82 KB | **-37% vs. Dec, -55% vs. Jun** |
| **1K rows, `ReadAllBufferedAsync`** | 3,209.6 us / 414.41 KB | 3,364.0 us / 575.47 KB | 988.0 us / 260.96 KB | 932.4 us / 260.82 KB | **-37% vs. Dec, -55% vs. Jun** |
| **1K rows, sync (class)** | 2,308.9 us / 258.73 KB | 2,563.4 us / 263.78 KB | 960.2 us / 259.43 KB | 945.2 us / 259.43 KB | Same |
| **1K rows, struct into `Span<T>`** | *(didn't exist)* | *(didn't exist)* | 935.8 us / 142.19 KB | 930.0 us / 142.19 KB | **-45%** vs. the previous sync class method |
| *Control: Dapper 1K rows* | *4,345.2 us / 419.51 KB* | *3,528.1 us / 430.16 KB* | 1,044.8 us / 420.05 KB | 941.6 us / 419.95 KB | *Same* |

> **Honest measurement note:** Compare the memory columns, not the times. Dapper became 3-5 times faster as well, so most of the drop from about 3,300 us to about 1,000 us comes from SQL Server 2025, `Microsoft.Data.SqlClient 8.0.0`, the newer runtimes, P-core pinning and proper warmup. The control shows these improvements in ValueSql itself:
> 1. **37-55% lower async allocations** for 1,000 rows. ValueSql async went from 1% better and 34% worse than Dapper to 38% better.
> 2. **Async is as fast as sync** for 1,000 rows within the noise. It was 31-46% slower.
> 3. **100-row async is as fast as Dapper** within the noise. It was 7-17% slower.
> 4. **The struct methods** did not exist before. They need 66% less memory than Dapper.
>
> Always benchmark your own queries and workload.

### Run the Benchmarks

Docker is required for every suite except `--micro`:

```bash
dotnet run -c Release -f net11.0 --project test/perf/AdaskoTheBeAsT.ValueSql.PerformanceTest -- --quick
```

| Switch | Measures |
|---|---|
| `--quick` | Reading 1, 100 and 1,000 rows compared with Dapper and EF Core |
| `--write` | Sending 1,000 rows as a TVP and with `SqlBulkCopy` (use Linux for realistic timings) |
| `--lob` | Reading large binary and text values |
| `--micro` | String cache, `ArrayBuffer<T>` and TVP adapters without a database |
| `--large` | Reading large result sets |

On .NET 10, the runtime's allocation counter sometimes returns zero or far too little for a benchmark that triggers garbage collections. Repeat the run when `Allocated` is `-` but the `Gen0` column is not.

### Optimization Techniques

- **Single-pass readers:** `CollectionsMarshal.SetCount`/`AsSpan` sync paths and direct `List<T>` async paths eliminate intermediate buffer copies.
- **`SequentialAccess | SingleResult` defaults:** `ValueSqlOptions.Default` streams TDS columns forward without buffering whole rows in `SqlClient`.
- **Single-lookup nullable reads:** `GetSql*` nullable getters (`GetNullableInt32`, `GetNullableGuid`, etc.) avoid separate `IsDBNull` + `Get*` lookups.
- **Single-copy binary reads:** `GetBytesFast` and `GetNullableBytes` return the array `SqlClient` read for the row. `GetFieldValue<byte[]>` copies it a second time.
- **`SqlDataRecord` TVPs:** `AddTableValuedParameter` reuses one record for all rows. When a TVP is a `DbDataReader` instead, `SqlClient` allocates an 8 KB buffer for every string and binary cell.
- **Name lookups only when needed:** `ReadAllWithOrdinals*` compares column names in place and builds the `SqlClient` name lookup only when the order differs.
- **Generated batch loops:** `ReadAllSync`, `ReadAllAsync`, `ReadAllInto`, and `ReadAllWithOrdinals*` hoist ordinals once and apply `[MethodImpl(MethodImplOptions.AggressiveOptimization)]`.
- **Low-level buffer access:** `nint` indexing, `MemoryMarshal.GetArrayDataReference`, `Unsafe.Add`, `[SkipLocalsInit]`, and `[MethodImpl(MethodImplOptions.NoInlining)]` throw helpers.
- **Per-query string deduplication:** `ValueSqlStringCache` uses a 256-slot pooled direct-mapped table with Fibonacci/Murmur hash mixing to deduplicate low-cardinality columns without polluting the global intern pool.
- **Zero-GC consumption:** `ReadAllInto(Span<T>)`, `ForEachSync` with struct `IValueSqlRowVisitor<T>`, `EnumerateSync` (`ref struct` enumerator), and reusable `ArrayBuffer<T>`.
- **.NET 11 `runtime-async=on` & Native AOT:** Compiled with `runtime-async=on` on `net11.0`, `IsAotCompatible`, `EnableTrimAnalyzer`, and O(1) `[ModuleInitializer]` registration in `ValueSqlMapperRegistry<T>`.

---

## Features

- **Zero Reflection & AOT-Compatible:** All mappers, TVP readers, and `MERGE` helpers are generated at compile time via Roslyn source generators and registered in `ValueSqlMapperRegistry<T>`.
- **Modern C# DTO Support:** Supports classes, structs, positional `record` / `readonly record struct` types (constructor parameters + `init` properties), inherited public properties, and nested types.
- **Flexible Ordinal Access:** `MapFast` / `ReadAllSync` / `ReadAllAsync` use compile-time positions; `Ordinals` + `MapWithOrdinals` / `ReadAllWithOrdinals*` resolve ordinals once per reader for `SELECT *` (with `Ordinals.IsSequential` fast-path detection).
- **Zero-GC Row & BLOB Consumption:** `ReadAllInto(Span<T>)`, `ForEachSync` (`IValueSqlRowVisitor<T>`), `EnumerateSync` (`ref struct`), reusable `ArrayBuffer<T>`, and pooled BLOB reads (`RecyclableMemoryStream`, RAII `RentedBytes`) that allocate no value array with `SequentialAccess`.
- **String Deduplication:** Mark low-cardinality columns with `[ValueSqlColumn(Deduplicate = true)]` to deduplicate retained strings via pooled `ValueSqlStringCache`.
- **TVP, Bulk Copy & `MERGE` Generation:** `[ValueSqlTvp]` generates `ToSqlDataRecords()` for table-valued parameters (`AddTableValuedParameter`) and a streaming `DbDataReader` (`ToDataReader()`) for `SqlBulkCopy`. `[ValueSqlMerge]` generates SQL Server `MERGE` helpers.
- **Flexible APIs:** Sync/async, single-row (`QueryFirstOrDefault*` & `QueryFirstOrDefaultStruct*`), buffered/streaming, and single-round-trip `NextResult` pagination (`QueryPaged*`).

---

## Installation

```bash
dotnet add package AdaskoTheBeAsT.ValueSql.SqlServer
```

For .NET 10.0 / .NET 11.0 runtime helpers (`ValueSqlReader`, `ValueSqlBulkReader`, `AddTableValuedParameter`, `ArrayBuffer<T>`, `ValueSqlStringCache`, `RentedBytes`):
```bash
dotnet add package AdaskoTheBeAsT.ValueSql.Runtime
```

The generated code uses `[SkipLocalsInit]`, which needs unsafe blocks. The `AdaskoTheBeAsT.ValueSql.SqlServer` package therefore sets `AllowUnsafeBlocks` to `true`, also in projects that reference it indirectly. A value you set yourself wins: with an explicit `false`, a project that contains mapped DTOs fails to build with `CS0227`.

---

## Quick Start

### 1. Define Your Model

Add `[ValueSqlMapper]` to a class, `record`, or `readonly record struct`. Optionally mark low-cardinality string columns with `[ValueSqlColumn(Deduplicate = true)]` or exclude properties with `[ValueSqlIgnore]`:

```csharp
using AdaskoTheBeAsT.ValueSql.Attributes;

[ValueSqlMapper]
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }

    [ValueSqlColumn(Deduplicate = true)]
    public string Category { get; set; } = string.Empty;

    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public Guid? ExternalId { get; set; }
}

// Positional readonly record struct DTOs are also supported:
[ValueSqlMapper]
public readonly record struct ProductSummary(
    int Id,
    string Name,
    decimal Price,
    [ValueSqlColumn(Deduplicate = true)] string Category);
```

### 2. Use the Generated Mapper

The source generator creates a `readonly struct` mapper (`ProductMapper`) with single-row and batch methods:

```csharp
using System.Data;
using Microsoft.Data.SqlClient;

await using var connection = new SqlConnection(connectionString);
await connection.OpenAsync();

await using var command = connection.CreateCommand();
command.CommandText = """
    SELECT Id, Name, Description, Price, Category, IsActive, CreatedAt, ExternalId
    FROM Products
    WHERE Id = @Id
    """;
command.Parameters.Add("@Id", SqlDbType.Int).Value = productId;

await using var reader = await command.ExecuteReaderAsync(
    CommandBehavior.SequentialAccess | CommandBehavior.SingleResult | CommandBehavior.SingleRow);

if (await reader.ReadAsync())
{
    var mapper = default(ProductMapper);
    var product = mapper.MapFast(reader);
}
```

---

## Usage Patterns

### Single Row Query

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime;

public async ValueTask<Product?> GetFirstAsync(CancellationToken ct = default)
{
    await using var connection = new SqlConnection(_connectionString);
    await connection.OpenAsync(ct);

    return await ValueSqlReader.QueryFirstOrDefaultAsync<Product, ProductMapper>(
        connection,
        "SELECT TOP 1 Id, Name, Description, Price, Category, IsActive, CreatedAt, ExternalId FROM Products",
        default,
        ct);
}

// For struct / readonly record struct DTOs, use QueryFirstOrDefaultStructAsync / QueryFirstOrDefaultStructSync:
public async ValueTask<ProductSummary?> GetFirstSummaryAsync(CancellationToken ct = default)
{
    await using var connection = new SqlConnection(_connectionString);
    await connection.OpenAsync(ct);

    return await ValueSqlReader.QueryFirstOrDefaultStructAsync<ProductSummary, ProductSummaryMapper>(
        connection,
        "SELECT TOP 1 Id, Name, Price, Category FROM Products",
        default,
        ct);
}
```

### Fast Batch Reading (`ReadAllSync` / `ReadAllAsync`)

Generated mappers expose hoisted, `[AggressiveOptimization]` batch loops:

```csharp
await using var connection = new SqlConnection(_connectionString);
await connection.OpenAsync(ct);

await using var command = connection.CreateCommand();
command.CommandText = "SELECT TOP 1000 Id, Name, Description, Price, Category, IsActive, CreatedAt, ExternalId FROM Products";

await using var reader = await command.ExecuteReaderAsync(
    CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct);

var mapper = default(ProductMapper);
List<Product> products = await mapper.ReadAllAsync(reader, estimatedCount: 1000, ct);
```

### Zero-GC Struct Consumption (`Span<T>`, `IValueSqlRowVisitor<T>`, `ArrayBuffer<T>`)

Avoid allocating per-row objects or `List<T>` arrays altogether on hot paths:

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime;
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

// 1. Read directly into a caller-owned Span<T> / pooled array
var buffer = new ProductSummary[1000];
var mapper = default(ProductSummaryMapper);
int count = mapper.ReadAllInto(reader, buffer);

// 2. Aggregate rows with a zero-alloc struct visitor
var visitor = default(SumPriceVisitor);
ValueSqlReader.ForEachSync<ProductSummary, ProductSummaryMapper, SumPriceVisitor>(reader, default, ref visitor);

// 3. Reuse a pooled ArrayBuffer<T> across queries (avoids LOH Gen2 GC for large structs)
using var pooled = new ArrayBuffer<ProductSummary>(1024);
pooled.Reset();
int read = ValueSqlReader.ReadIntoBufferSync<ProductSummary, ProductSummaryMapper>(reader, default, pooled);
ReadOnlySpan<ProductSummary> rows = pooled.WrittenSpan;

private struct SumPriceVisitor : IValueSqlRowVisitor<ProductSummary>
{
    public decimal TotalPrice;
    public void Visit(in ProductSummary row) => TotalPrice += row.Price;
}
```

### Streaming Large Result Sets

```csharp
public async IAsyncEnumerable<Product> StreamAllAsync(
    [EnumeratorCancellation] CancellationToken ct = default)
{
    await using var connection = new SqlConnection(_connectionString);
    await connection.OpenAsync(ct);

    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT Id, Name, Description, Price, Category, IsActive, CreatedAt, ExternalId FROM Products";

    await using var reader = await command.ExecuteReaderAsync(
        CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct);

    var mapper = default(ProductMapper);
    await foreach (var product in ValueSqlBulkReader.StreamAsync<Product, ProductMapper>(reader, mapper, ct))
    {
        yield return product;
    }
}
```

### Column-Order-Independent Mapping (recommended for `SELECT *`)

`MapFast` and `ReadAllSync`/`ReadAllAsync` read columns by hard-coded position in property-declaration order. When column order may differ (such as `SELECT *`), use the generated `Ordinals` struct or `ReadAllWithOrdinalsSync`/`ReadAllWithOrdinalsAsync`. Each `Ordinals` instance is local and thread-safe, and automatically detects sequential layouts via `Ordinals.IsSequential`.

Open the reader **without** `SequentialAccess`. That flag only allows reading columns from left to right, so a reordered column list would throw `InvalidOperationException`:

```csharp
await using var reader = await command.ExecuteReaderAsync(CommandBehavior.SingleResult, ct);

var mapper = default(ProductMapper);
List<Product> results = await mapper.ReadAllWithOrdinalsAsync(reader, cancellationToken: ct);
```

### Sending Rows: `SqlBulkCopy` & Table-Valued Parameters

Decorate a DTO with `[ValueSqlTvp]`. The default mode generates `ToSqlDataRecords` for table-valued parameters. `TvpGenerationMode.Both` adds `ToDataReader` for `SqlBulkCopy`:

```csharp
using AdaskoTheBeAsT.ValueSql.Attributes;

[ValueSqlTvp("dbo.ProductTvp", GenerationMode = TvpGenerationMode.Both)]
public class Product { /* ... */ }
```

Use `ToDataReader` for `SqlBulkCopy` and `AddTableValuedParameter` for a TVP:

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime;

// SqlBulkCopy: columns are matched by position, so add ColumnMappings if the table order differs
using var dataReader = default(ProductTvpMapper).ToDataReader(products);
using var bulkCopy = new SqlBulkCopy(connection) { DestinationTableName = "dbo.Products" };
await bulkCopy.WriteToServerAsync(dataReader, ct);

// Table-valued parameter: the property order must match the table type
await using var command = connection.CreateCommand();
command.CommandText = "INSERT INTO dbo.Products SELECT * FROM @Items";
command.Parameters.AddTableValuedParameter("@Items", products, default(ProductTvpMapper));
await command.ExecuteNonQueryAsync(ct);
```

- An empty collection is sent as an empty table. Assigning an empty `ToSqlDataRecords` sequence to `SqlParameter.Value` yourself makes `SqlClient` throw.
- A lazy query is copied to a list first, because `SqlClient` enumerates the rows twice.
- `ToDataReader` also works as a TVP value, but it allocates over 100 times as much memory (see the write benchmarks above).

### Reading BLOBs (`RentedBytes` & `RecyclableMemoryStream`)

Open the reader with `SequentialAccess`. The bytes then go from the network buffer into pooled memory, and no array is allocated for the value. Without that flag `SqlClient` has already allocated the array, and these methods use it without copying it again.

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

// RAII handle: Dispose returns a rented buffer to ArrayPool<byte>.Shared
using var payload = reader.GetBinaryAsRentedBytes(ordinal);
if (!payload.IsEmpty)
{
    Process(payload.Span);
}
```

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

// Or copy into a pooled RecyclableMemoryStream (null for DBNull)
await using var stream = await reader.GetBinaryAsStreamOrNullAsync(ordinal, ct);
```

`GetBytesFast` and `GetNullableBytes` return a normal `byte[]` that you can keep. Every row gets its own array. Without `SequentialAccess`, reading the same column of the same row twice returns the same array, so copy it before changing it.

### Large Values and Async

Keep `SequentialAccess` (the `ValueSqlOptions.Default` setting) when you read multi-megabyte values with async methods. Without it, `SqlClient` 8.0.0 re-reads the packets it has already received each time it waits for more data. The large-value benchmarks above show the cost for one 5 MB `nvarchar(max)` value.

### Pagination with Total Count (`NextResult` Pattern)

```csharp
var sql = """
    SELECT Id, Name, Description, Price, Category, IsActive, CreatedAt, ExternalId
    FROM Products
    WHERE CategoryId = @catId
    ORDER BY Id OFFSET @skip ROWS FETCH NEXT @take ROWS ONLY;
    SELECT COUNT(*) FROM Products WHERE CategoryId = @catId;
    """;

var result = await ValueSqlReader.QueryPagedAsync<Product, ProductMapper>(
    connection, sql, default, skip: 0, take: 50,
    cmd => cmd.Parameters.Add("@catId", SqlDbType.Int).Value = categoryId);

Console.WriteLine($"Items: {result.Items.Count}, Total: {result.TotalCount}, HasMore: {result.HasMore(0)}");
```

---

## When to Use Sync vs. Async

| Scenario | Recommendation | Why |
|----------|----------------|-----|
| **ASP.NET Core Web API / gRPC / Blazor Server** | **Async** | Thread-pool scalability under concurrency. The extra cost is small: about 5% for one row, nothing measurable for 1,000 rows |
| **Background Jobs / Console Tools / Batch ETL** | **Sync** | Zero async overhead, lowest single-row allocation (4.32 KB), works with `ref struct` `EnumerateSync` and `Span<T>` `ReadAllInto` |

---

## Generated Code

For a model with `[ValueSqlMapper]`:

```csharp
using AdaskoTheBeAsT.ValueSql.Attributes;

[ValueSqlMapper]
public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
}
```

ValueSql generates a `readonly struct ProductMapper` with:
- `public readonly struct Ordinals` (per-reader ordinal resolution + `bool IsSequential`)
- `MapFast(SqlDataReader)` and `MapWithOrdinals(SqlDataReader, in Ordinals)`
- `ReadAllSync`, `ReadAllAsync`, `ReadAllInto(SqlDataReader, Span<Product>)`
- `ReadAllWithOrdinalsSync`, `ReadAllWithOrdinalsAsync`
- `ValueSqlStringCache` overloads when any property/parameter sets `[ValueSqlColumn(Deduplicate = true)]`
- `[ModuleInitializer]` registration into `ValueSqlMapperRegistry<Product>` for AOT-safe lookup

---

## Configuration

### Column Name Mapping & Deduplication

Use `[ValueSqlColumn]` for custom column names and string deduplication, and `[ValueSqlIgnore]` to exclude computed properties:

```csharp
using AdaskoTheBeAsT.ValueSql.Attributes;

[ValueSqlMapper]
public class Product
{
    [ValueSqlColumn("product_id")]
    public int Id { get; set; }

    [ValueSqlColumn("product_name")]
    public string Name { get; set; } = string.Empty;

    [ValueSqlColumn("category_name", Deduplicate = true)]
    public string Category { get; set; } = string.Empty;

    [ValueSqlIgnore]
    public string DisplayLabel => $"{Name} ({Category})";
}
```

### Nullable Handling

Nullable reference and value-type properties are handled automatically using single-lookup `GetSql*` helpers (`GetNullableInt32`, `GetNullableGuid`, `GetNullableString`, `GetNullableBytes`, etc.).

---

## Architecture

```
AdaskoTheBeAsT.ValueSql/
├── src/
│   ├── AdaskoTheBeAsT.ValueSql/           # Core abstractions & attributes (netstandard2.0)
│   │   ├── Abstractions/                  # IValueSqlMapper, IValueSqlTvpMapper, ...
│   │   └── Attributes/                    # ValueSqlMapper, ValueSqlColumn, ValueSqlIgnore, ValueSqlTvp, ValueSqlMerge
│   │
│   ├── AdaskoTheBeAsT.ValueSql.Runtime/   # High-perf runtime (net11.0;net10.0, AOT-compatible, runtime-async=on on net11)
│   │   ├── ValueSqlReader.cs              # Single/bulk/paged/ForEach/Enumerate/ReadInto APIs
│   │   ├── ValueSqlBulkReader.cs          # Single-pass bulk & streaming APIs
│   │   ├── ValueSqlOptions.cs             # Immutable options (SequentialAccess | SingleResult default)
│   │   ├── ValueSqlStringCache.cs         # 256-slot pooled string deduplication cache
│   │   ├── ValueSqlMapperRegistry.cs      # AOT-safe O(1) static generic mapper registry
│   │   ├── ValueSqlRowEnumerator.cs       # Zero-GC ref struct enumerator
│   │   ├── IValueSqlRowVisitor.cs         # Zero-GC struct row visitor contract
│   │   ├── UnsafeReaderExtensions.cs      # Single-lookup GetSql* nullable & single-copy binary helpers
│   │   ├── SqlParameterCollectionExtensions.cs # AddTableValuedParameter
│   │   └── Buffering/                     # ArrayBuffer<T>, BinaryReaderExtensions, RentedBytes
│   │
│   ├── AdaskoTheBeAsT.ValueSql.Shared/    # Shared incremental source-generator pipeline
│   └── AdaskoTheBeAsT.ValueSql.SqlServer/ # SQL Server Roslyn source generator
│       ├── SqlServerMapperClassGenerator.cs
│       ├── SqlServerTvpMapperClassGenerator.cs
│       ├── SqlServerTvpScriptGenerator.cs
│       └── SqlServerMergeGenerator.cs
```

---

## Why ValueSql?

| Feature | ValueSql | Dapper | EF Core |
|---------|----------|--------|---------|
| Compile-time source generation | Yes | No | Partial (compiled queries) |
| Zero reflection & Native AOT | Yes | No | Limited |
| `readonly struct` mappers | Yes | No | No |
| Direct `SqlDataReader` + `SequentialAccess` | Yes | No | No |
| Zero-GC `Span<T>` / visitor / `ArrayBuffer<T>` | Yes | No | No |
| Per-query string deduplication | Yes | No | No |
| Generated TVP, `SqlBulkCopy` & `MERGE` code | Yes | No | No |
| Memory efficiency (1K rows) | **142 KB (struct) / 259 KB (class)** | 420 KB | 686 KB |

---

## Roadmap

- [x] SQL Server provider (`.NET 10` & `.NET 11` with `runtime-async=on`, AOT-compatible)
- [x] Column-order-independent mapping (`Ordinals` + `MapWithOrdinals` / `ReadAllWithOrdinals*`)
- [x] Positional `record` / `readonly record struct` & inheritance support
- [x] Single-pass bulk reader & zero-GC `Span<T>` / visitor / `ArrayBuffer<T>` / `ref struct` enumerator APIs
- [x] Pooled string deduplication (`ValueSqlStringCache`) & pooled BLOB reads (`RentedBytes`)
- [x] Table-valued parameters (`SqlDataRecord`), `SqlBulkCopy` streaming (`DbDataReader`) & `MERGE` generator
- [ ] PostgreSQL provider
- [ ] MySQL provider
- [ ] Batch command support

---

## Contributing

Contributions are welcome! Please feel free to submit a Pull Request.

1. Fork the repository
2. Create your feature branch (`git checkout -b feature/amazing-feature`)
3. Commit your changes (`git commit -m 'Add some amazing feature'`)
4. Push to the branch (`git push origin feature/amazing-feature`)
5. Open a Pull Request

---

## License

This project is licensed under the Apache-2.0 License - see the [LICENSE](LICENSE) file for details.

---

## Acknowledgments

- Inspired by [Dapper](https://github.com/DapperLib/Dapper) - the original micro-ORM
- Architecture patterns from [AdaskoTheBeAsT.Identity.Dapper](https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.Identity.Dapper)
- Low-level optimization techniques inspired by AXON and AdaskoTheBeAsT.TimeSeries

---

**Made with high performance in mind by [AdaskoTheBeAsT](https://github.com/AdaskoTheBeAsT)**
