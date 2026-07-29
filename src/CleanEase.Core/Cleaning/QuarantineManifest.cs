namespace CleanEase.Core.Cleaning;

/// <summary>
/// 隔离区内部清单。它包含技术路径，但不会被 UI 读取或展示。
/// </summary>
internal sealed class QuarantineManifest
{
    public int Version { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public List<QuarantineRoot> Roots { get; set; } = [];

    public List<QuarantineEntry> Entries { get; set; } = [];
}

internal sealed class QuarantineRoot
{
    public string RuleId { get; set; } = string.Empty;

    public string OriginalRoot { get; set; } = string.Empty;

    public string StorageKey { get; set; } = string.Empty;
}

internal sealed class QuarantineEntry
{
    public string RuleId { get; set; } = string.Empty;

    public string OriginalPath { get; set; } = string.Empty;

    public string QuarantinedPath { get; set; } = string.Empty;

    public long Size { get; set; }
}
