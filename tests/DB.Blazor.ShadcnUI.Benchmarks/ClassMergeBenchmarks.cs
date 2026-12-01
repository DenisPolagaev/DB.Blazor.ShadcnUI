using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Jobs;

namespace DB.Blazor.ShadcnUI.Benchmarks;

/// <summary>
/// The hot path every component pays on render: joining its own class list with the consumer's
/// <c>Class</c> and running tailwind-merge. Run with <c>dotnet run -c Release</c> from this folder.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(RuntimeMoniker.Net10_0)]
public class ClassMergeBenchmarks
{
    private const string ButtonClasses =
        "cn-button inline-flex items-center justify-center gap-2 whitespace-nowrap rounded-md text-sm font-medium " +
        "transition-colors focus-visible:outline-none focus-visible:ring-[3px] disabled:pointer-events-none " +
        "disabled:opacity-50 [&_svg]:pointer-events-none [&_svg]:shrink-0 h-9 px-4 py-2 bg-primary text-primary-foreground";

    private const string TableCellClasses =
        "cn-table-cell p-2 align-middle whitespace-nowrap text-sm [&:has([role=checkbox])]:pr-0";

    private const string CardClasses =
        "cn-card bg-card text-card-foreground flex flex-col gap-6 rounded-xl border py-6 shadow-sm";

    [Benchmark(Baseline = true)]
    public string? MergeButtonOverride() => Cn.Merge(ButtonClasses, "h-12 px-8 bg-secondary");

    [Benchmark]
    public string? MergeCellNoOverride() => Cn.Merge(TableCellClasses, null);

    [Benchmark]
    public string? MergeRingVariant() => Cn.Merge(CardClasses, "focus-visible:ring");

    [Benchmark]
    public string? MergeConflictingGroups() =>
        TwMerge.Merge("shadow-sm shadow-red-500 ring-2 ring-inset inset-0 inset-4 px-4 p-2");

    [Benchmark]
    public string? JoinPair() => Cn.Join("cn-card", "p-4");
}
