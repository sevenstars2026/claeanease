using CleanEase.Core.Mapping;

namespace CleanEase.Core.Safety;

/// <summary>
/// 文件系统操作共用的最后一道安全边界。
/// </summary>
internal static class SafePathPolicy
{
    private static readonly HashSet<string> ProtectedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".db", ".db3", ".sqlite", ".sqlite3", ".edb",
            ".pst", ".ost",
            ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
            ".pdf", ".rtf", ".txt", ".md", ".csv",
            ".zip", ".7z", ".rar",
            ".exe", ".dll", ".sys", ".inf", ".cat", ".msi", ".msp"
        };

    /// <summary>
    /// 验证白名单根目录本身是否足够具体且没有被替换成目录联接点。
    /// </summary>
    public static bool IsSafeRoot(string rootPath)
    {
        string fullPath;
        try
        {
            fullPath = NormalizeDirectory(rootPath);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException)
        {
            return false;
        }

        var systemDrive = Path.GetPathRoot(
            Environment.GetFolderPath(Environment.SpecialFolder.Windows));
        var candidateDrive = Path.GetPathRoot(fullPath);
        if (string.IsNullOrWhiteSpace(systemDrive)
            || !string.Equals(systemDrive, candidateDrive, StringComparison.OrdinalIgnoreCase))
        {
            // 产品定义是 C 盘（系统盘）清理器，不跨卷处理文件。
            return false;
        }

        var criticalExactPaths = new[]
        {
            systemDrive,
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (criticalExactPaths
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .Any(path => IsSamePath(fullPath, path)))
        {
            return false;
        }

        // 至少要求“盘符 + 两层目录”，防止宽泛规则误把 C:\Users 等当成清理根。
        var relative = fullPath.Substring(candidateDrive!.Length);
        var depth = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries).Length;
        if (depth < 2 || !Directory.Exists(fullPath))
        {
            return false;
        }

        try
        {
            return (File.GetAttributes(fullPath) & FileAttributes.ReparsePoint) == 0;
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public static bool IsCandidateFile(
        string filePath,
        string allowedRoot,
        PathMappingRule rule,
        DateTime utcNow)
    {
        if (!IsUnderRoot(filePath, allowedRoot))
        {
            return false;
        }

        if (ProtectedExtensions.Contains(Path.GetExtension(filePath)))
        {
            return false;
        }

        try
        {
            var lastWrite = File.GetLastWriteTimeUtc(filePath);
            return lastWrite <= utcNow - rule.MinimumFileAge;
        }
        catch (Exception exception) when (
            exception is UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public static bool IsUnderRoot(string candidatePath, string rootPath)
    {
        try
        {
            var candidate = Path.GetFullPath(candidatePath);
            var root = NormalizeDirectory(rootPath);
            var rootWithSeparator = root + Path.DirectorySeparatorChar;

            return candidate.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static bool IsSamePath(string left, string right)
    {
        try
        {
            return string.Equals(
                NormalizeDirectory(left),
                NormalizeDirectory(right),
                StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static string NormalizeDirectory(string path) =>
        Path.GetFullPath(path)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
