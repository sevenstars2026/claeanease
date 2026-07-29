namespace CleanEase.Core.Models;

/// <summary>
/// 扫描过程中遇到的非致命问题。消息中不包含原始磁盘路径。
/// </summary>
public sealed record ScanWarning(string ItemName, string Message);

/// <summary>
/// 扫描进度，可安全地通过 IProgress 回送到 UI 线程。
/// </summary>
public sealed record ScanProgress(int Completed, int Total, string CurrentItemName);

/// <summary>
/// 一次完整扫描的返回值。
/// </summary>
public sealed record ScanResult(
    IReadOnlyList<CleanItem> Items,
    IReadOnlyList<ScanWarning> Warnings);
