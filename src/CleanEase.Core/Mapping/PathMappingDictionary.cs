using CleanEase.Core.Models;

namespace CleanEase.Core.Mapping;

/// <summary>
/// CleanEase 的初始路径“大白话”字典。
/// 只有这里登记的目录才可能进入扫描和清理流程。
/// </summary>
public static class PathMappingDictionary
{
    public static IReadOnlyList<PathMappingRule> Rules { get; } =
    [
        new(
            Id: "user-temp",
            Name: "软件运行留下的临时文件",
            Category: "系统瘦身",
            SafetyLevel: SafetyLevel.Green,
            Description: "程序用完后遗留的临时碎片；正在使用的文件会自动跳过。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates: ["%TEMP%"],
            MinimumFileAge: TimeSpan.FromDays(1)),

        new(
            Id: "windows-temp",
            Name: "Windows 临时文件",
            Category: "系统瘦身",
            SafetyLevel: SafetyLevel.Green,
            Description: "Windows 和安装程序留下的临时文件；最近一天产生的内容先保留。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates: [@"%WINDIR%\Temp"],
            MinimumFileAge: TimeSpan.FromDays(1)),

        new(
            Id: "crash-reports",
            Name: "程序崩溃报告",
            Category: "故障记录",
            SafetyLevel: SafetyLevel.Green,
            Description: "软件异常退出时生成的诊断报告，不影响软件正常使用。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates:
            [
                @"%LOCALAPPDATA%\CrashDumps",
                @"%PROGRAMDATA%\Microsoft\Windows\WER\ReportArchive",
                @"%PROGRAMDATA%\Microsoft\Windows\WER\ReportQueue"
            ],
            MinimumFileAge: TimeSpan.FromDays(7)),

        new(
            Id: "windows-update-downloads",
            Name: "Windows 更新下载残留",
            Category: "系统更新",
            SafetyLevel: SafetyLevel.Yellow,
            Description: "可能含有尚在使用的更新文件；当前版本只计算大小，不会直接清理。",
            CleanupPolicy: CleanupPolicy.ScanOnly,
            PathTemplates: [@"%WINDIR%\SoftwareDistribution\Download"],
            MinimumFileAge: TimeSpan.FromDays(30)),

        new(
            Id: "chrome-cache",
            Name: "Chrome 网页缓存",
            Category: "浏览器缓存",
            SafetyLevel: SafetyLevel.Yellow,
            Description: "清理后首次打开常用网页可能稍慢，但收藏夹和保存的密码不会受影响。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates:
            [
                @"%LOCALAPPDATA%\Google\Chrome\User Data\*\Cache\Cache_Data",
                @"%LOCALAPPDATA%\Google\Chrome\User Data\*\Code Cache",
                @"%LOCALAPPDATA%\Google\Chrome\User Data\*\GPUCache"
            ],
            MinimumFileAge: TimeSpan.Zero),

        new(
            Id: "edge-cache",
            Name: "Edge 网页缓存",
            Category: "浏览器缓存",
            SafetyLevel: SafetyLevel.Yellow,
            Description: "清理后首次打开常用网页可能稍慢，但收藏夹和保存的密码不会受影响。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates:
            [
                @"%LOCALAPPDATA%\Microsoft\Edge\User Data\*\Cache\Cache_Data",
                @"%LOCALAPPDATA%\Microsoft\Edge\User Data\*\Code Cache",
                @"%LOCALAPPDATA%\Microsoft\Edge\User Data\*\GPUCache"
            ],
            MinimumFileAge: TimeSpan.Zero),

        new(
            Id: "wechat-cache",
            Name: "微信聊天缓存",
            Category: "聊天软件缓存",
            SafetyLevel: SafetyLevel.Yellow,
            Description: "只处理微信明确标记为 Cache 的缓存，不触碰聊天数据库和接收文件。",
            CleanupPolicy: CleanupPolicy.Quarantine,
            PathTemplates:
            [
                @"%USERPROFILE%\Documents\WeChat Files\*\FileStorage\Cache"
            ],
            MinimumFileAge: TimeSpan.FromDays(30)),

        new(
            Id: "qq-temp",
            Name: "QQ 运行缓存",
            Category: "聊天软件缓存",
            SafetyLevel: SafetyLevel.Yellow,
            Description: "不同 QQ 版本的目录含义不一致；当前版本只计算大小，不会直接清理。",
            CleanupPolicy: CleanupPolicy.ScanOnly,
            PathTemplates:
            [
                @"%APPDATA%\Tencent\QQ\Temp"
            ],
            MinimumFileAge: TimeSpan.FromDays(30))
    ];
}
