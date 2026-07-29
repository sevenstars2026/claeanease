using CleanEase.Core.Mapping;

namespace CleanEase.Core.Safety;

/// <summary>
/// 不跟随目录联接点的迭代式文件遍历器。
/// </summary>
internal static class SafeFileWalker
{
    public static IEnumerable<string> EnumerateCandidateFiles(
        PathMappingRule rule,
        string root,
        Action<string> reportWarning,
        CancellationToken cancellationToken)
    {
        if (!SafePathPolicy.IsSafeRoot(root))
        {
            reportWarning("目录未通过安全校验，已跳过。");
            yield break;
        }

        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(root);
        var utcNow = DateTime.UtcNow;

        while (pendingDirectories.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = pendingDirectories.Pop();

            string[] files;
            try
            {
                files = Directory.GetFiles(current);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException or IOException)
            {
                reportWarning("有少量文件无权访问或正在使用，已安全跳过。");
                files = [];
            }

            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (SafePathPolicy.IsCandidateFile(file, root, rule, utcNow))
                {
                    yield return file;
                }
            }

            string[] childDirectories;
            try
            {
                childDirectories = Directory.GetDirectories(current);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException or IOException)
            {
                reportWarning("有少量子目录无权访问，已安全跳过。");
                continue;
            }

            foreach (var child in childDirectories)
            {
                try
                {
                    var attributes = File.GetAttributes(child);
                    if ((attributes & FileAttributes.ReparsePoint) == 0
                        && SafePathPolicy.IsUnderRoot(child, root))
                    {
                        pendingDirectories.Push(child);
                    }
                }
                catch (Exception exception) when (
                    exception is UnauthorizedAccessException or IOException)
                {
                    reportWarning("有少量特殊目录无法确认安全性，已跳过。");
                }
            }
        }
    }
}
