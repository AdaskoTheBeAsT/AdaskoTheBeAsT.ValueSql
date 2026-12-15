![AdaskoTheBeAsT.ValueSql Logo](Logo.png)

# AdaskoTheBeAsT.ValueSql

[![Build Status](https://img.shields.io/badge/build-passing-brightgreen)](https://github.com/AdaskoTheBeAsT/AdaskoTheBeAsT.ValueSql)
[![NuGet](https://img.shields.io/badge/nuget-v0.2.0-blue)](https://www.nuget.org/packages/AdaskoTheBeAsT.ValueSql.SqlServer)
[![License](https://img.shields.io/badge/license-Apache--2.0-green)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0%20%7C%2011.0-purple)](https://dotnet.microsoft.com/)

**High-performance, AOT-compatible, source-generated data access library for .NET 10 and .NET 11, with consistently lower allocations than Dapper and EF Core.**

ValueSql generates optimized mapping, Table-Valued Parameter (TVP), and `MERGE` code at compile time via Roslyn source generators, eliminating reflection and minimizing GC pressure. On `.NET 11`, `AdaskoTheBeAsT.ValueSql.Runtime` compiles with `runtime-async=on` to remove async state-machine overhead.

---

## Performance

### Benchmark Environment

| Component | Specification |
|-----------|---------------|
| **CPU** | Intel Core i9-13980HX (24 cores / 32 threads, pinned to P-cores `Affinity = 0xFFFF`) |
| **RAM** | 128 GB |
| **OS** | Windows 11 Pro (Build 26300) |
| **Runtimes** | .NET 10.0.16 and .NET 11.0.1 (`runtime-async=on`), X64 RyuJIT `x86-64-v3` |
| **Driver & DB** | `Microsoft.Data.SqlClient 8.0.0`, SQL Server 2025 (Testcontainers, 100,000 rows) |
| **Harness** | BenchmarkDotNet `v0.16.0-preview.2` (`ShortRun`, `WarmupCount=3`, `IterationCount=8`) |

### End-to-End SQL Server 2025 Results (`--quick`)

| Scenario / Method | .NET 10.0.16 Mean | .NET 10.0.16 Alloc | .NET 11.0.1 (`runtime-async`) Mean | .NET 11.0.1 Alloc |
|---|---:|---:|---:|---:|
| **1 row** | | | | |
| ValueSql Sync (`QueryFirstOrDefaultSync`) | **362.1 us** | **4.32 KB** | **370.7 us** | **4.32 KB** |
| ValueSql Async (`QueryFirstOrDefaultAsync`) | 387.0 us | 5.93 KB | 388.0 us | **5.71 KB** |
| Dapper | 396.6 us | 6.48 KB | 401.1 us | 6.39 KB |
| EF Core (`AsNoTracking`) | 515.0 us | 74.72 KB | 515.1 us | 74.54 KB |
| **100 rows** | | | | |
| ValueSql `ReadAllSync` | **541.3 us** | **30.04 KB** | 567.7 us | **30.04 KB** |
| ValueSql `ReadAllAsync` | 553.1 us | 31.57 KB | **562.2 us** | 31.42 KB |
| Dapper | 569.4 us | 48.36 KB | 589.6 us | 48.27 KB |
| EF Core (`AsNoTracking`) | 762.9 us | 134.35 KB | 785.3 us | 134.13 KB |
| **1,000 rows** | | | | |
| ValueSql Struct `ArrayBuffer` Reuse | **947.9 us** | **142.19 KB** | 983.9 us | **142.19 KB** |
| ValueSql Struct `ReadAllInto(Span<T>)` | 974.8 us | **142.19 KB** | **956.7 us** | **142.19 KB** |
| ValueSql Struct `ForEachSync` Visitor | 966.9 us | **142.19 KB** | 979.6 us | **142.19 KB** |
| ValueSql `ReadAllAsync` (class) | 990.5 us | 260.96 KB | **958.5 us** | 260.81 KB |
| ValueSql Dedup Sync (class + `[ValueSqlColumn(Deduplicate = true)]`) | 962.7 us | 259.45 KB | 968.8 us | 259.45 KB (0 Gen1) |
| ValueSql `ReadAllSync` (class) | 968.2 us | 259.43 KB | 970.4 us | 259.43 KB |
| ValueSql Buffered (`ReadAllBufferedAsync`) | 972.1 us | 260.96 KB | 978.9 us | 260.81 KB |
| Dapper | 990.5 us | 420.05 KB | 998.3 us | 419.95 KB |
| ValueSql Struct `ReadAllSync` (`List<ProductStruct>`) | 1,021.2 us | 236.00 KB | 1,016.2 us | 236.00 KB |
| EF Core (`AsNoTracking`) | 1,400.1 us | 686.43 KB | 1,416.2 us | 686.17 KB |

**Highlights vs. Dapper & EF Core:**
- **1 row:** ValueSql Sync allocates **33% less memory than Dapper** (4.32 KB vs. 6.48 KB) and **94% less than EF Core** (74.72 KB), while running 8-9% faster than Dapper.
- **100 rows:** ValueSql allocates **35-38% less memory than Dapper** with **0 Gen0 GCs** (vs. 0.98 Gen0/1K ops in Dapper).
- **1,000 rows (class DTO):** ValueSql `ReadAllSync`/`ReadAllAsync`/`Buffered` allocate **38% less memory than Dapper** (259-261 KB vs. 420 KB) and **62% less than EF Core** (686 KB).
- **1,000 rows (zero-GC struct paths):** `ArrayBuffer` reuse, `ReadAllInto(Span<T>)`, and `ForEachSync` all hit the **142.19 KB** `SqlClient` floor (**66% less memory than Dapper**, **79% less than EF Core**, **0 bytes** for row containers, **0 Gen1/Gen2 GCs**).
- **.NET 11 `runtime-async=on`:** Trimmed async allocation on every async benchmark and improved `ReadAllAsync` (1K rows) from 990.5 us on .NET 10 to **958.5 us** on .NET 11, beating sync `ReadAllSync` (970.4 us).

### Runtime Micro-Benchmarks (`--micro`, 1,000 rows per operation)

| Method | .NET 10.0.16 Mean | .NET 10.0.16 Alloc | .NET 11.0.1 Mean | .NET 11.0.1 Alloc | Takeaway |
|---|---:|---:|---:|---:|---|
| `TVP ToDataReader(List<T>) x1K` | **458.8 ns** | **0 B** | **460.5 ns** | **0 B** | 74x faster than `ToSqlDataRecords`, stack-allocated |
| `ValueSqlStringCache.GetOrAdd(Span) x1K` | **2,903.9 ns** | **376 B** | **2,824.6 ns** | **376 B** | **99.0% less memory**, **1.85x faster** than `new string` |
| `new string(Span)` baseline x1K | 5,439.4 ns | 37,600 B | 5,204.0 ns | 37,600 B | Baseline (1,000 duplicate string allocations) |
| `ArrayBuffer<ProductStruct>` Reset+Fill x1K | **4,142.5 ns** | **0 B** | **3,737.2 ns** | **0 B** | **16-18x faster**, **0 B** (avoids 96 KB LOH/Gen2 GC) |
| `List<ProductStruct>` Alloc+Fill x1K | 66,837.3 ns | 96,081 B | 67,716.9 ns | 96,079 B | Triggers LOH Gen2 GC (`> 85 KB` array) |
| `TVP ToSqlDataRecords(List<T>) x1K` | 34,374.9 ns | 42,144 B | 34,225.0 ns | 42,144 B | `List<T>` fast path |
| `TVP ToSqlDataRecords(T[]) x1K` | 34,549.5 ns | 42,136 B | 34,422.5 ns | 42,136 B | Array fast path |
| `TVP ToSqlDataRecords(IEnumerable<T>) x1K` | 36,380.8 ns | 42,216 B | 35,961.5 ns | 42,216 B | Enumerable fallback |

### Comparison vs. Previous ValueSql Versions

Measured on the same Intel Core i9-13980HX machine against two saved previous baselines (**v0.4.0/v1.0**, Dec 2025 on .NET 10.0.1 / SQL Server 2022, and **pre-refactor**, Jun 2026 on .NET 10.0.9). Dapper ran in every suite as a control group (~420 KB for 1K rows across all runs):

| Scenario | Prev Dec 2025 | Prev Jun 2026 | New .NET 10 | New .NET 11 | Memory Change vs. Previous |
|---|---:|---:|---:|---:|---|
| **1 row, Async** | 537.4 us / 5.99 KB | 711.7 us / 16.41 KB | 387.0 us / 5.93 KB | 388.0 us / **5.71 KB** | **-5% to -65%** |
| **1 row, Sync** | *(n/a)* | *(n/a)* | **362.1 us / 4.32 KB** | 370.7 us / **4.32 KB** | **-28% vs. prev best** |
| **100 rows, Async** | 1,068.1 us / 43.66 KB | 1,087.9 us / 73.28 KB | **553.1 us / 31.57 KB** | 562.2 us / **31.42 KB** | **-28% vs. Dec / -57% vs. Jun** |
| **100 rows, Sync** | 3,748.3 us / 29.83 KB | 1,120.2 us / 34.38 KB | **541.3 us / 30.04 KB** | 567.7 us / **30.04 KB** | Flat vs. Dec / **-13% vs. Jun** |
| **1K rows, Async (`ReadAllAsync`)** | 3,378.4 us / 414.41 KB | 3,385.2 us / 575.46 KB | 990.5 us / 260.96 KB | **958.5 us / 260.81 KB** | **-37% vs. Dec / -55% vs. Jun** |
| **1K rows, `Buffered`** | 3,209.6 us / 414.41 KB | 3,364.0 us / 575.47 KB | 972.1 us / 260.96 KB | 978.9 us / **260.81 KB** | **-37% vs. Dec / -55% vs. Jun** |
| **1K rows, Sync (class)** | 2,308.9 us / 258.73 KB | 2,563.4 us / 263.78 KB | 968.2 us / 259.43 KB | 970.4 us / 259.43 KB | Flat (at class DTO floor) |
| **1K rows, Zero-GC Struct** | *(didn't exist)* | *(didn't exist)* | **947.9 us / 142.19 KB** | 956.7 us / **142.19 KB** | **-45% vs. prev Sync / -66% vs. prev Async** |
| *Control: Dapper 1K rows* | *4,345.2 us / 419.51 KB* | *3,528.1 us / 430.16 KB* | *990.5 us / 420.05 KB* | *998.3 us / 419.95 KB* | *Control unchanged (~420 KB)* |

> **Honest measurement note:** A large portion of the raw microsecond drop (~3,300 us -> ~960 us) is shared by the Dapper control due to SQL Server 2025, `Microsoft.Data.SqlClient 8.0.0`, `.NET 10.0.16`/`.NET 11.0.1`, P-core pinning, and proper warmup (`StdDev` dropped from 250-2,338 us down to 5-24 us). The pure ValueSql library wins proven against the Dapper control are:
> 1. **37-55% lower async allocations** on 1K rows (eliminating double-buffering; ValueSql Async went from 1% better / 34% worse than Dapper to **38% less memory than Dapper**).
> 2. **Async-vs-sync parity:** Previous ValueSql Async was 31-46% slower than Sync on 1K rows; now it matches Sync on .NET 10 and beats Sync on .NET 11.
> 3. **100-row async flipped ahead of Dapper** (previously 7-17% slower than Dapper; now 3-5% faster with 35% less memory).
> 4. **New 142.19 KB zero-GC struct tier** (**66% less memory than Dapper**).
> Always benchmark against your own queries and workload.

### Optimization Techniques

- **Single-pass readers:** `CollectionsMarshal.SetCount`/`AsSpan` sync paths and direct `List<T>` async paths eliminate intermediate buffer copies.
- **`SequentialAccess | SingleResult` defaults:** `ValueSqlOptions.Default` streams TDS columns forward without buffering whole rows in `SqlClient`.
- **Single-lookup nullable & binary reads:** `GetSql*` nullable getters (`GetNullableInt32`, `GetNullableGuid`, etc.) and `GetSqlBinary` avoid separate `IsDBNull` + `Get*` lookups.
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
- **Zero-GC Row & BLOB Consumption:** `ReadAllInto(Span<T>)`, `ForEachSync` (`IValueSqlRowVisitor<T>`), `EnumerateSync` (`ref struct`), reusable `ArrayBuffer<T>`, and zero-copy BLOB streaming (`IBufferWriter<byte>`, RAII `RentedBytes`).
- **String Deduplication:** Mark low-cardinality columns with `[ValueSqlColumn(Deduplicate = true)]` to deduplicate retained strings via pooled `ValueSqlStringCache`.
- **TVP Streaming & `MERGE` Generation:** `[ValueSqlTvp]` generates a zero-alloc `DbDataReader` (`ToDataReader()`) for `SqlBulkCopy` and `SqlDbType.Structured` streaming (plus `ToSqlDataRecords()`), and `[ValueSqlMerge]` generates SQL Server `MERGE` helpers.
- **Flexible APIs:** Sync/async, single-row (`QueryFirstOrDefault*` & `QueryFirstOrDefaultStruct*`), buffered/streaming, and single-round-trip `NextResult` pagination (`QueryPaged*`).

---

## Installation

```bash
dotnet add package AdaskoTheBeAsT.ValueSql.SqlServer
```

For .NET 10.0 / .NET 11.0 runtime helpers (`ValueSqlReader`, `ValueSqlBulkReader`, `ArrayBuffer<T>`, `ValueSqlStringCache`, `RentedBytes`):
```bash
dotnet add package AdaskoTheBeAsT.ValueSql.Runtime
```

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

```csharp
await using var reader = await command.ExecuteReaderAsync(
    CommandBehavior.SequentialAccess | CommandBehavior.SingleResult, ct);

var mapper = default(ProductMapper);
List<Product> results = await mapper.ReadAllWithOrdinalsAsync(reader, cancellationToken: ct);
```

### TVP Streaming (`ToDataReader`) & `SqlBulkCopy`

Decorate a DTO with `[ValueSqlTvp]` to generate a `DbDataReader`-backed streaming adapter (`ToDataReader`) and `SqlDataRecord` enumerator (`ToSqlDataRecords`):

```csharp
[ValueSqlTvp(TypeName = "dbo.ProductTvp")]
public class Product { /* ... */ }

var tvpMapper = default(ProductTvpMapper);

// Stream directly into SqlBulkCopy (0 B reader allocation via stack allocation, ~460 ns for 1K rows)
using var dataReader = tvpMapper.ToDataReader(products);
using var bulkCopy = new SqlBulkCopy(connection) { DestinationTableName = "dbo.Products" };
await bulkCopy.WriteToServerAsync(dataReader, ct);

// Or pass directly as a SqlDbType.Structured TVP parameter
var param = command.Parameters.Add("@Items", SqlDbType.Structured);
param.TypeName = "dbo.ProductTvp";
param.Value = tvpMapper.ToDataReader(products);
```

### Zero-Copy BLOB Reading (`RentedBytes` & `RecyclableMemoryStream`)

```csharp
using AdaskoTheBeAsT.ValueSql.Runtime.Buffering;

// RAII pooled buffer (automatically returns to ArrayPool<byte>.Shared on Dispose)
using var payload = reader.GetBinaryAsRentedBytes(ordinal);
if (!payload.IsEmpty)
{
    Process(payload.Span);
}

// Or stream directly into a RecyclableMemoryStream via IBufferWriter<byte> (returns null without renting on DBNull)
await using var stream = await reader.GetBinaryAsStreamOrNullAsync(ordinal, ct);
```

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
| **ASP.NET Core Web API / gRPC / Blazor Server** | **Async** | Thread-pool scalability under concurrency; on .NET 11 with `runtime-async=on`, async matches or beats sync even on single-request latency |
| **Background Jobs / Console Tools / Batch ETL** | **Sync** | Zero async overhead, lowest single-row allocation (4.32 KB), works with `ref struct` `EnumerateSync` and `Span<T>` `ReadAllInto` |

---

## Generated Code

For a model with `[ValueSqlMapper]`:

```csharp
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

Use `[Column]` (DataAnnotations) or `[ValueSqlColumn]` for custom column names and string deduplication, and `[ValueSqlIgnore]` to exclude computed properties:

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
│   │   ├── UnsafeReaderExtensions.cs      # Single-lookup GetSql* nullable & GetSqlBinary helpers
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
| Generated TVP `DbDataReader` streaming & `MERGE` | Yes | No | No |
| Memory efficiency (1K rows) | **142 KB (struct) / 259 KB (class)** | 420 KB | 686 KB |

---

## Roadmap

- [x] SQL Server provider (`.NET 10` & `.NET 11` with `runtime-async=on`, AOT-compatible)
- [x] Column-order-independent mapping (`Ordinals` + `MapWithOrdinals` / `ReadAllWithOrdinals*`)
- [x] Positional `record` / `readonly record struct` & inheritance support
- [x] Single-pass bulk reader & zero-GC `Span<T>` / visitor / `ArrayBuffer<T>` / `ref struct` enumerator APIs
- [x] Pooled string deduplication (`ValueSqlStringCache`) & zero-copy BLOB streaming (`RentedBytes`)
- [x] TVP `DbDataReader` streaming (`SqlBulkCopy` / `SqlDbType.Structured`) & `MERGE` generator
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
