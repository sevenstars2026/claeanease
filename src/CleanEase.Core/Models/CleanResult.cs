namespace CleanEase.Core.Models;

/// <summary>
/// UI 传给清理器的明确选择。
/// 黄色项目必须同时满足 IsSelected 和 YellowRiskConfirmed。
/// </summary>
public sealed record CleanRequest(
    CleanItem Item,
    bool IsSelected,
    bool YellowRiskConfirmed);

/// <summary>
/// 单个项目未能处理时的大白话结果，不向 UI 泄露磁盘路径。
/// </summary>
public sealed record CleanIssue(string ItemName, string Message);

/// <summary>
/// 一次隔离操作的结果。
/// </summary>
public sealed record CleanResult(
    long MovedBytes,
    int MovedFileCount,
    string? ManifestPath,
    IReadOnlyList<CleanIssue> Issues);

/// <summary>
/// 从隔离区恢复文件的结果。
/// </summary>
public sealed record RestoreResult(
    int RestoredFileCount,
    IReadOnlyList<CleanIssue> Issues);
