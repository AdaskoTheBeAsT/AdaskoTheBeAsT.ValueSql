using System;
using System.Linq;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Benchmarks;
using AdaskoTheBeAsT.ValueSql.PerformanceTest.Infrastructure;
using BenchmarkDotNet.Configs;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;

// Pin to P-cores (cores 0-15 = 0xFFFF) on hybrid Intel CPUs for reproducible measurements.
var pCoreAffinity = new IntPtr(0xFFFF);

var isMicro = args.Contains("--micro", StringComparer.OrdinalIgnoreCase);
var isQuick = args.Contains("--quick", StringComparer.OrdinalIgnoreCase);
var isLarge = args.Contains("--large", StringComparer.OrdinalIgnoreCase);
var bdnArgs = args.Where(static a =>
    !string.Equals(a, "--micro", StringComparison.OrdinalIgnoreCase) &&
    !string.Equals(a, "--quick", StringComparison.OrdinalIgnoreCase) &&
    !string.Equals(a, "--large", StringComparison.OrdinalIgnoreCase)).ToArray();

if (isMicro)
{
    var microConfig = ManualConfig.Create(DefaultConfig.Instance)
        .AddJob(Job.ShortRun
            .WithWarmupCount(3)
            .WithIterationCount(8)
            .WithAffinity(pCoreAffinity))
        .WithOptions(ConfigOptions.JoinSummary);

    await BenchmarkRunner.RunAsync<RuntimeMicroBenchmarks>(microConfig, bdnArgs).ConfigureAwait(false);
    return;
}

await using var sharedDb = new DatabaseSetup(allowExternalEnv: true);
if (sharedDb.OwnsContainer)
{
    Console.WriteLine("Starting shared SQL Server 2025 container for BenchmarkDotNet run...");
    await sharedDb.InitializeAsync().ConfigureAwait(false);
    Environment.SetEnvironmentVariable(DatabaseSetup.ConnectionStringEnvVar, sharedDb.ConnectionString);
}

var job = Job.ShortRun
    .WithWarmupCount(3)
    .WithIterationCount(8)
    .WithAffinity(pCoreAffinity);

var config = ManualConfig.Create(DefaultConfig.Instance)
    .AddJob(job)
    .WithOptions(ConfigOptions.JoinSummary);

if (isQuick)
{
    await BenchmarkRunner.RunAsync<QuickBenchmarks>(config, bdnArgs).ConfigureAwait(false);
}
else if (isLarge)
{
    await BenchmarkRunner.RunAsync<LargeDatasetBenchmarks>(config, bdnArgs).ConfigureAwait(false);
}
else
{
    await BenchmarkRunner.RunAsync(
        [
            typeof(QueryBenchmarks),
            typeof(LargeDatasetBenchmarks),
        ],
        config,
        bdnArgs).ConfigureAwait(false);
}
