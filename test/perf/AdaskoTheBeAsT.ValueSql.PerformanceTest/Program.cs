using System;
using System.Collections.Generic;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

const string microSwitch = "--micro";

// Pin to P-cores (cores 0-15 = 0xFFFF) on hybrid Intel CPUs for reproducible measurements.
var pCoreAffinity = new IntPtr(0xFFFF);

var suites = new Dictionary<string, Type[]>(StringComparer.OrdinalIgnoreCase)
{
    [microSwitch] = [typeof(RuntimeMicroBenchmarks)],
    ["--quick"] = [typeof(QuickBenchmarks)],
    ["--write"] = [typeof(WriteBenchmarks)],
    ["--lob"] = [typeof(LobBenchmarks)],
    ["--large"] = [typeof(LargeDatasetBenchmarks)],
};

var suiteSwitch = args.FirstOrDefault(suites.ContainsKey);
var benchmarks = suiteSwitch is null
    ? [typeof(QueryBenchmarks), typeof(LargeDatasetBenchmarks)]
    : suites[suiteSwitch];
var bdnArgs = args.Where(a => !suites.ContainsKey(a)).ToArray();

var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(Job.ShortRun
        .WithWarmupCount(3)
        .WithIterationCount(8)
        .WithAffinity(pCoreAffinity))
    .WithOptions(ConfigOptions.JoinSummary);

if (string.Equals(suiteSwitch, microSwitch, StringComparison.OrdinalIgnoreCase))
{
    await BenchmarkRunner.RunAsync(benchmarks, config, bdnArgs).ConfigureAwait(false);
    return;
}

await using var sharedDb = new DatabaseSetup();
if (sharedDb.OwnsContainer)
{
    Console.WriteLine("Starting shared SQL Server 2025 container for BenchmarkDotNet run...");
    await sharedDb.InitializeAsync().ConfigureAwait(false);
    Environment.SetEnvironmentVariable(DatabaseSetup.ConnectionStringEnvVar, sharedDb.ConnectionString);
}

await BenchmarkRunner.RunAsync(benchmarks, config, bdnArgs).ConfigureAwait(false);
