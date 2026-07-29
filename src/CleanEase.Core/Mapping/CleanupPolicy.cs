namespace CleanEase.Core.Mapping;

/// <summary>
/// 白名单规则允许执行的最高动作。
/// ScanOnly 可用于“能识别、但 MVP 暂不安全处理”的目录。
/// </summary>
public enum CleanupPolicy
{
    ScanOnly = 0,
    Quarantine = 1
}
