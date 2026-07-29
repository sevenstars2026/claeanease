namespace CleanEase.Core.Mapping;

/// <summary>
/// 把环境变量路径模板解析为本机真实存在的目录。
/// 通配符按目录层逐层展开，不使用全盘搜索。
/// </summary>
internal static class PathTemplateResolver
{
    public static IReadOnlyList<string> Resolve(PathMappingRule rule)
    {
        var results = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var template in rule.PathTemplates)
        {
            foreach (var path in ResolveTemplate(template))
            {
                results.Add(path);
            }
        }

        return results.ToArray();
    }

    private static IEnumerable<string> ResolveTemplate(string template)
    {
        var expanded = Environment.ExpandEnvironmentVariables(template);
        if (expanded.Contains('%'))
        {
            // 环境变量不存在时保留百分号；此模板直接视为不可用。
            yield break;
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(expanded);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException)
        {
            yield break;
        }

        if (!fullPath.Contains('*') && !fullPath.Contains('?'))
        {
            if (Directory.Exists(fullPath))
            {
                yield return TrimEndingSeparator(fullPath);
            }

            yield break;
        }

        var root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrWhiteSpace(root))
        {
            yield break;
        }

        var relative = fullPath.Substring(root.Length);
        var segments = relative.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        IEnumerable<string> candidates = [root];
        foreach (var segment in segments)
        {
            var nextCandidates = new List<string>();
            foreach (var parent in candidates)
            {
                if (segment.Contains('*') || segment.Contains('?'))
                {
                    try
                    {
                        nextCandidates.AddRange(
                            Directory.EnumerateDirectories(parent, segment, SearchOption.TopDirectoryOnly));
                    }
                    catch (Exception exception) when (
                        exception is UnauthorizedAccessException or IOException)
                    {
                        // 某个候选目录不可访问时只跳过该分支，不能让整次扫描失败。
                    }
                }
                else
                {
                    var next = Path.Combine(parent, segment);
                    if (Directory.Exists(next))
                    {
                        nextCandidates.Add(next);
                    }
                }
            }

            candidates = nextCandidates;
        }

        foreach (var candidate in candidates)
        {
            yield return TrimEndingSeparator(Path.GetFullPath(candidate));
        }
    }

    private static string TrimEndingSeparator(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
