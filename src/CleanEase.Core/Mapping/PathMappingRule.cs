using CleanEase.Core.Models;

namespace CleanEase.Core.Mapping;

/// <summary>
/// 一条内置白名单规则。模板可使用环境变量和单层通配符。
/// </summary>
public sealed record PathMappingRule(
    string Id,
    string Name,
    string Category,
    SafetyLevel SafetyLevel,
    string Description,
    CleanupPolicy CleanupPolicy,
    IReadOnlyList<string> PathTemplates,
    TimeSpan MinimumFileAge);
