namespace CleanEase.Core.Models;

/// <summary>
/// 一条可展示的扫描结果。
/// 注意：Path 只供核心层定位文件，UI ViewModel 故意不暴露该字段。
/// </summary>
public sealed record CleanItem(
    string Name,
    string Category,
    string Path,
    long Size,
    SafetyLevel SafetyLevel,
    string Description,
    bool CanClean)
{
    /// <summary>
    /// 内部白名单规则编号。清理器会用它重新解析规则，不能只相信 Path。
    /// </summary>
    internal string RuleId { get; init; } = string.Empty;
}
