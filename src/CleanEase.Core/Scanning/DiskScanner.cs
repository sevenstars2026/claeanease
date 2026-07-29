using System.Collections.Concurrent;
using CleanEase.Core.Mapping;
using CleanEase.Core.Models;
using CleanEase.Core.Safety;

namespace CleanEase.Core.Scanning;

/// <summary>
/// 对白名单目录执行受控并发扫描。
/// 文件系统 API 本身是同步的，因此每个扫描任务放在线程池运行，不阻塞 UI 线程。
/// </summary>
public sealed class DiskScanner
{
    private readonly IReadOnlyList<PathMappingRule> _rules;
    private readonly int _maxParallelism;

    public DiskScanner(
        IEnumerable<PathMappingRule>? rules = null,
        int maxParallelism = 4)
    {
        _rules = (rules ?? PathMappingDictionary.Rules).ToArray();
        _maxParallelism = Math.Min(8, Math.Max(1, maxParallelism));
    }

    public async Task<ScanResult> ScanAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var warnings = new ConcurrentBag<ScanWarning>();
        var workItems = _rules
            .SelectMany(rule => PathTemplateResolver.Resolve(rule)
                .Select(root => (Rule: rule, Root: root)))
            .ToArray();

        using var gate = new SemaphoreSlim(_maxParallelism);
        var completed = 0;

        var tasks = workItems.Select(async workItem =>
        {
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                return await Task.Run(
                    () => ScanOneRoot(workItem.Rule, workItem.Root, warnings, cancellationToken),
                    cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                gate.Release();
                var current = Interlocked.Increment(ref completed);
                progress?.Report(new ScanProgress(
                    current,
                    workItems.Length,
                    workItem.Rule.Name));
            }
        });

        var scannedItems = await Task.WhenAll(tasks).ConfigureAwait(false);
        var items = scannedItems
            .Where(item => item is not null && item.Size > 0)
            .Cast<CleanItem>()
            .OrderBy(item => item.SafetyLevel)
            .ThenBy(item => item.Category, StringComparer.Ordinal)
            .ThenByDescending(item => item.Size)
            .ToArray();

        var distinctWarnings = warnings
            .Distinct()
            .OrderBy(warning => warning.ItemName, StringComparer.Ordinal)
            .ToArray();

        return new ScanResult(items, distinctWarnings);
    }

    private static CleanItem? ScanOneRoot(
        PathMappingRule rule,
        string root,
        ConcurrentBag<ScanWarning> warnings,
        CancellationToken cancellationToken)
    {
        long totalSize = 0;

        void ReportWarning(string message) =>
            warnings.Add(new ScanWarning(rule.Name, message));

        foreach (var file in SafeFileWalker.EnumerateCandidateFiles(
                     rule,
                     root,
                     ReportWarning,
                     cancellationToken))
        {
            try
            {
                var length = new FileInfo(file).Length;
                totalSize = length > long.MaxValue - totalSize
                    ? long.MaxValue
                    : totalSize + length;
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException or IOException)
            {
                ReportWarning("有少量文件在扫描时发生变化，已安全跳过。");
            }
        }

        if (totalSize <= 0)
        {
            return null;
        }

        return new CleanItem(
            Name: rule.Name,
            Category: rule.Category,
            Path: root,
            Size: totalSize,
            SafetyLevel: rule.SafetyLevel,
            Description: rule.Description,
            CanClean: rule.CleanupPolicy == CleanupPolicy.Quarantine
                      && rule.SafetyLevel != SafetyLevel.Red)
        {
            RuleId = rule.Id
        };
    }
}
