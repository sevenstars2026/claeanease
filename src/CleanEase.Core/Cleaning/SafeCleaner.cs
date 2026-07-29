using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CleanEase.Core.Mapping;
using CleanEase.Core.Models;
using CleanEase.Core.Safety;

namespace CleanEase.Core.Cleaning;

/// <summary>
/// 只对白名单内、由用户明确选择的绿/黄项目执行“移动到隔离区”。
/// 本类没有永久删除 API，这是有意的安全设计。
/// </summary>
public sealed class SafeCleaner
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    private readonly IReadOnlyDictionary<string, PathMappingRule> _rules;
    private readonly string _quarantineRoot;

    public SafeCleaner(
        IEnumerable<PathMappingRule>? rules = null,
        string? quarantineRoot = null)
    {
        _rules = (rules ?? PathMappingDictionary.Rules)
            .ToDictionary(rule => rule.Id, StringComparer.Ordinal);

        _quarantineRoot = quarantineRoot
            ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CleanEase",
                "Quarantine");
    }

    public async Task<CleanResult> CleanAsync(
        IEnumerable<CleanRequest> requests,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var issues = new List<CleanIssue>();
        var approved = new List<(CleanItem Item, PathMappingRule Rule, string Root)>();

        foreach (var request in requests.Where(request => request.IsSelected))
        {
            if (!TryApprove(request, out var rule, out var root, out var reason))
            {
                issues.Add(new CleanIssue(request.Item.Name, reason));
                continue;
            }

            approved.Add((request.Item, rule!, root!));
        }

        if (approved.Count == 0)
        {
            return new CleanResult(0, 0, null, issues);
        }

        var sourceDrive = Path.GetPathRoot(approved[0].Root);
        var quarantineDrive = Path.GetPathRoot(Path.GetFullPath(_quarantineRoot));
        if (!string.Equals(sourceDrive, quarantineDrive, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new CleanIssue(
                "安全隔离区",
                "隔离区不在系统盘，为避免跨盘复制后删除，已取消本次清理。"));
            return new CleanResult(0, 0, null, issues);
        }

        var sessionDirectory = Path.Combine(
            _quarantineRoot,
            $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
        var filesDirectory = Path.Combine(sessionDirectory, "files");
        var manifestPath = Path.Combine(sessionDirectory, "manifest.json");

        Directory.CreateDirectory(filesDirectory);

        var manifest = new QuarantineManifest();
        foreach (var entry in approved)
        {
            manifest.Roots.Add(new QuarantineRoot
            {
                RuleId = entry.Rule.Id,
                OriginalRoot = entry.Root,
                StorageKey = CreateStorageKey(entry.Rule.Id, entry.Root)
            });
        }

        // 在移动第一个文件之前先落盘根目录映射；异常退出时仍有恢复依据。
        await SaveManifestAtomicallyAsync(manifestPath, manifest).ConfigureAwait(false);

        long movedBytes = 0;
        var movedFileCount = 0;

        foreach (var approvedItem in approved)
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report($"正在安全整理：{approvedItem.Item.Name}");

            var rootInfo = manifest.Roots.First(root =>
                root.RuleId == approvedItem.Rule.Id
                && SafePathPolicy.IsSamePath(root.OriginalRoot, approvedItem.Root));

            void ReportWarning(string message) =>
                issues.Add(new CleanIssue(approvedItem.Item.Name, message));

            foreach (var file in SafeFileWalker.EnumerateCandidateFiles(
                         approvedItem.Rule,
                         approvedItem.Root,
                         ReportWarning,
                         cancellationToken))
            {
                cancellationToken.ThrowIfCancellationRequested();

                try
                {
                    // 相对路径只能由已验证根目录产生；目标位置还会再做一次边界检查。
                    var normalizedSourceRoot =
                        SafePathPolicy.NormalizeDirectory(approvedItem.Root);
                    var relativePath = file.Substring(normalizedSourceRoot.Length + 1);
                    var destination = Path.Combine(
                        filesDirectory,
                        rootInfo.StorageKey,
                        relativePath);

                    if (!SafePathPolicy.IsUnderRoot(destination, filesDirectory))
                    {
                        issues.Add(new CleanIssue(
                            approvedItem.Item.Name,
                            "某个文件未通过目标路径校验，已跳过。"));
                        continue;
                    }

                    if (File.Exists(destination) || Directory.Exists(destination))
                    {
                        issues.Add(new CleanIssue(
                            approvedItem.Item.Name,
                            "隔离区中已有同名内容，为避免覆盖，已保留原文件。"));
                        continue;
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

                    var size = new FileInfo(file).Length;
                    File.Move(file, destination);

                    manifest.Entries.Add(new QuarantineEntry
                    {
                        RuleId = approvedItem.Rule.Id,
                        OriginalPath = file,
                        QuarantinedPath = destination,
                        Size = size
                    });

                    movedBytes = size > long.MaxValue - movedBytes
                        ? long.MaxValue
                        : movedBytes + size;
                    movedFileCount++;

                    // 分批刷新清单，兼顾性能与异常退出后的可恢复性。
                    if (movedFileCount % 100 == 0)
                    {
                        await SaveManifestAtomicallyAsync(manifestPath, manifest)
                            .ConfigureAwait(false);
                    }
                }
                catch (Exception exception) when (
                    exception is UnauthorizedAccessException or IOException)
                {
                    issues.Add(new CleanIssue(
                        approvedItem.Item.Name,
                        "有少量文件正在使用或权限不足，已安全保留原文件。"));
                }
            }
        }

        await SaveManifestAtomicallyAsync(manifestPath, manifest).ConfigureAwait(false);
        return new CleanResult(movedBytes, movedFileCount, manifestPath, issues);
    }

    /// <summary>
    /// 按清单恢复隔离文件。恢复时仍重新验证白名单，且从不覆盖现有文件。
    /// </summary>
    public async Task<RestoreResult> RestoreAsync(
        string manifestPath,
        CancellationToken cancellationToken = default)
    {
        var issues = new List<CleanIssue>();
        if (!SafePathPolicy.IsUnderRoot(manifestPath, _quarantineRoot)
            || !File.Exists(manifestPath))
        {
            return new RestoreResult(
                0,
                [new CleanIssue("恢复", "这不是 CleanEase 创建的有效隔离清单。")]);
        }

        QuarantineManifest? manifest;
        using (var stream = File.OpenRead(manifestPath))
        {
            manifest = await JsonSerializer.DeserializeAsync<QuarantineManifest>(
                stream,
                JsonOptions,
                cancellationToken).ConfigureAwait(false);
        }

        if (manifest is null || manifest.Version != 1)
        {
            return new RestoreResult(
                0,
                [new CleanIssue("恢复", "隔离清单版本无效，未移动任何文件。")]);
        }

        var sessionDirectory = Path.GetDirectoryName(Path.GetFullPath(manifestPath))!;
        var restored = 0;
        var remainingEntries = new List<QuarantineEntry>();

        // 如果应用恰好在“移动成功、刷新清单之前”异常退出，可根据会话开始前
        // 已写入的根目录映射和隔离区相对路径重建恢复条目。
        var effectiveEntries = manifest.Entries.ToDictionary(
            entry => entry.QuarantinedPath,
            StringComparer.OrdinalIgnoreCase);
        foreach (var rootInfo in manifest.Roots)
        {
            if (!_rules.TryGetValue(rootInfo.RuleId, out var rootRule)
                || !IsCurrentlyAuthorizedRoot(rootRule, rootInfo.OriginalRoot))
            {
                continue;
            }

            var storageDirectory = Path.Combine(
                sessionDirectory,
                "files",
                rootInfo.StorageKey);
            if (!SafePathPolicy.IsUnderRoot(storageDirectory, sessionDirectory))
            {
                continue;
            }

            foreach (var quarantinedFile in EnumerateQuarantinedFiles(storageDirectory))
            {
                if (effectiveEntries.ContainsKey(quarantinedFile))
                {
                    continue;
                }

                var relativePath = quarantinedFile.Substring(
                    SafePathPolicy.NormalizeDirectory(storageDirectory).Length + 1);
                var originalPath = Path.Combine(rootInfo.OriginalRoot, relativePath);
                if (!SafePathPolicy.IsUnderRoot(originalPath, rootInfo.OriginalRoot))
                {
                    continue;
                }

                long size;
                try
                {
                    size = new FileInfo(quarantinedFile).Length;
                }
                catch (Exception exception) when (
                    exception is UnauthorizedAccessException or IOException)
                {
                    continue;
                }

                effectiveEntries[quarantinedFile] = new QuarantineEntry
                {
                    RuleId = rootInfo.RuleId,
                    OriginalPath = originalPath,
                    QuarantinedPath = quarantinedFile,
                    Size = size
                };
            }
        }

        manifest.Entries = effectiveEntries.Values.ToList();
        foreach (var entry in manifest.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var rootInfo = manifest.Roots.FirstOrDefault(root =>
                root.RuleId == entry.RuleId
                && SafePathPolicy.IsUnderRoot(entry.OriginalPath, root.OriginalRoot));

            if (rootInfo is null
                || !_rules.TryGetValue(entry.RuleId, out var rule)
                || !IsCurrentlyAuthorizedRoot(rule, rootInfo.OriginalRoot)
                || !SafePathPolicy.IsUnderRoot(entry.QuarantinedPath, sessionDirectory)
                || !File.Exists(entry.QuarantinedPath))
            {
                issues.Add(new CleanIssue("恢复", "某个隔离文件未通过安全校验，已保持原状。"));
                remainingEntries.Add(entry);
                continue;
            }

            if (File.Exists(entry.OriginalPath))
            {
                issues.Add(new CleanIssue("恢复", "原位置已有同名文件，为避免覆盖，已保留隔离副本。"));
                remainingEntries.Add(entry);
                continue;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(entry.OriginalPath)!);
                File.Move(entry.QuarantinedPath, entry.OriginalPath);
                restored++;
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException or IOException)
            {
                issues.Add(new CleanIssue("恢复", "某个文件暂时无法恢复，隔离副本仍然保留。"));
                remainingEntries.Add(entry);
            }
        }

        manifest.Entries = remainingEntries;
        await SaveManifestAtomicallyAsync(manifestPath, manifest).ConfigureAwait(false);
        return new RestoreResult(restored, issues);
    }

    private bool TryApprove(
        CleanRequest request,
        out PathMappingRule? rule,
        out string? normalizedRoot,
        out string reason)
    {
        rule = null;
        normalizedRoot = null;

        if (request.Item.SafetyLevel == SafetyLevel.Red)
        {
            reason = "红色高危项目受到保护，CleanEase 永远不会批量处理。";
            return false;
        }

        if (request.Item.SafetyLevel == SafetyLevel.Yellow
            && !request.YellowRiskConfirmed)
        {
            reason = "黄色项目尚未确认影响，已保持原状。";
            return false;
        }

        if (string.IsNullOrWhiteSpace(request.Item.RuleId)
            || !_rules.TryGetValue(request.Item.RuleId, out rule))
        {
            reason = "项目不在内置安全白名单中，已拒绝处理。";
            return false;
        }

        if (rule.SafetyLevel != request.Item.SafetyLevel
            || rule.SafetyLevel == SafetyLevel.Red
            || rule.CleanupPolicy != CleanupPolicy.Quarantine
            || !request.Item.CanClean)
        {
            reason = "该项目当前只允许查看，不允许直接清理。";
            return false;
        }

        try
        {
            normalizedRoot = SafePathPolicy.NormalizeDirectory(request.Item.Path);
        }
        catch (Exception exception) when (
            exception is ArgumentException or NotSupportedException)
        {
            reason = "目录格式未通过安全校验，已拒绝处理。";
            return false;
        }

        if (!IsCurrentlyAuthorizedRoot(rule, normalizedRoot)
            || !SafePathPolicy.IsSafeRoot(normalizedRoot))
        {
            reason = "目录未通过白名单复核，已拒绝处理。";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private static bool IsCurrentlyAuthorizedRoot(PathMappingRule rule, string candidateRoot) =>
        PathTemplateResolver.Resolve(rule)
            .Any(root => SafePathPolicy.IsSamePath(root, candidateRoot));

    private static string CreateStorageKey(string ruleId, string root)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(root));
        var hexadecimal = BitConverter.ToString(bytes).Replace("-", string.Empty);
        return $"{ruleId}-{hexadecimal.Substring(0, 12)}";
    }

    private static IEnumerable<string> EnumerateQuarantinedFiles(string storageDirectory)
    {
        if (!Directory.Exists(storageDirectory))
        {
            yield break;
        }

        var pending = new Stack<string>();
        pending.Push(storageDirectory);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            string[] files;
            string[] childDirectories;
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                {
                    continue;
                }

                files = Directory.GetFiles(current);
                childDirectories = Directory.GetDirectories(current);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException or IOException)
            {
                // 无法验证的隔离内容保持原状，不冒险恢复。
                continue;
            }

            foreach (var file in files)
            {
                if (SafePathPolicy.IsUnderRoot(file, storageDirectory))
                {
                    yield return file;
                }
            }

            foreach (var child in childDirectories)
            {
                if (SafePathPolicy.IsUnderRoot(child, storageDirectory))
                {
                    pending.Push(child);
                }
            }
        }
    }

    private static async Task SaveManifestAtomicallyAsync(
        string manifestPath,
        QuarantineManifest manifest)
    {
        var temporaryPath = manifestPath + ".tmp";
        using (var stream = new FileStream(
                   temporaryPath,
                   FileMode.Create,
                   FileAccess.Write,
                   FileShare.None,
                   bufferSize: 16 * 1024,
                   useAsync: true))
        {
            await JsonSerializer.SerializeAsync(stream, manifest, JsonOptions)
                .ConfigureAwait(false);
            await stream.FlushAsync().ConfigureAwait(false);
        }

        if (File.Exists(manifestPath))
        {
            // NTFS 上的 Replace 是原子替换；旧清单不会出现“写到一半”的状态。
            File.Replace(temporaryPath, manifestPath, destinationBackupFileName: null);
        }
        else
        {
            File.Move(temporaryPath, manifestPath);
        }
    }
}
