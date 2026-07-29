using System;
using System.IO;
using CleanEase.Core.Cleaning;
using CleanEase.Core.Mapping;
using CleanEase.Core.Models;
using CleanEase.Core.Scanning;

// 这个冒烟测试不依赖 NuGet 测试框架，可在离线环境中直接运行。
var testRoot = Path.Combine(
    Path.GetTempPath(),
    "CleanEase-SmokeTests",
    Guid.NewGuid().ToString("N"));
var sourceRoot = Path.Combine(testRoot, "source", "cache");
var quarantineRoot = Path.Combine(testRoot, "quarantine");

try
{
    Directory.CreateDirectory(sourceRoot);
    var removableFile = Path.Combine(sourceRoot, "cache.tmp");
    var protectedDatabase = Path.Combine(sourceRoot, "chat.db");
    File.WriteAllBytes(removableFile, new byte[4096]);
    File.WriteAllBytes(protectedDatabase, new byte[8192]);

    var testRule = new PathMappingRule(
        Id: "smoke-test-cache",
        Name: "测试缓存",
        Category: "自动测试",
        SafetyLevel: SafetyLevel.Green,
        Description: "只用于验证扫描、隔离和恢复。",
        CleanupPolicy: CleanupPolicy.Quarantine,
        PathTemplates: [sourceRoot],
        MinimumFileAge: TimeSpan.Zero);

    var scanner = new DiskScanner([testRule], maxParallelism: 2);
    var scan = await scanner.ScanAsync();
    Assert(scan.Items.Count == 1, "扫描器应找到一个白名单项目。");
    Assert(scan.Items[0].Size == 4096, "受保护的 .db 文件不应计入可清理大小。");

    var cleaner = new SafeCleaner([testRule], quarantineRoot);
    var clean = await cleaner.CleanAsync(
        [new CleanRequest(scan.Items[0], IsSelected: true, YellowRiskConfirmed: true)]);

    Assert(clean.MovedFileCount == 1, "应只隔离普通缓存文件。");
    Assert(!File.Exists(removableFile), "普通缓存文件应已移入隔离区。");
    Assert(File.Exists(protectedDatabase), "聊天数据库必须留在原位。");
    Assert(clean.ManifestPath is not null, "清理后必须生成恢复清单。");

    var restore = await cleaner.RestoreAsync(clean.ManifestPath!);
    Assert(restore.RestoredFileCount == 1, "隔离文件应可恢复。");
    Assert(File.Exists(removableFile), "恢复后普通缓存文件应回到原位。");

    Console.WriteLine("CleanEase 冒烟测试通过：扫描、保护、隔离、恢复均符合预期。");
    return 0;
}
finally
{
    // 测试只清理由本进程创建、带随机 GUID 的临时目录。
    if (Directory.Exists(testRoot))
    {
        Directory.Delete(testRoot, recursive: true);
    }
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
