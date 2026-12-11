using System.Collections.Generic;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 内置清理规则清单。
    /// 原则：只列「删掉会自动重建」的位置；不碰用户文档、程序安装目录、
    /// Windows.old、页面文件、注册表，也不做注册表清理。
    /// </summary>
    public static class RuleRegistry
    {
        public static List<CleanRule> CreateDefault()
        {
            var list = new List<CleanRule>();

            list.Add(Make("user-temp", "用户临时文件", "临时文件",
                "当前账户的 %TEMP% 与 LocalAppData\\Temp，程序运行时产生的临时文件。",
                new string[] { "%TEMP%", "%LOCALAPPDATA%\\Temp" }, false, true, false));

            list.Add(Make("all-users-temp", "所有用户临时文件", "临时文件",
                "本机每个账户的临时目录，需要管理员权限。",
                new string[] { "%SystemDrive%\\Users\\*\\AppData\\Local\\Temp" }, true, true, false));

            list.Add(Make("win-temp", "Windows 临时文件", "临时文件",
                "各盘 Windows\\Temp，安装程序和系统服务留下的临时文件。",
                new string[] { "{ROOT}Windows\\Temp" }, true, true, false));

            list.Add(Make("browser-cache", "浏览器缓存", "浏览器缓存",
                "Chrome / Edge / Firefox 的网页与脚本缓存，不含书签、密码和登录状态。",
                new string[]
                {
                    "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\Cache",
                    "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\Code Cache",
                    "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\GPUCache",
                    "%LOCALAPPDATA%\\Google\\Chrome\\User Data\\*\\Service Worker\\CacheStorage",
                    "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\Cache",
                    "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\Code Cache",
                    "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\GPUCache",
                    "%LOCALAPPDATA%\\Microsoft\\Edge\\User Data\\*\\Service Worker\\CacheStorage",
                    "%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles\\*\\cache2",
                    "%LOCALAPPDATA%\\Mozilla\\Firefox\\Profiles\\*\\startupCache"
                }, false, true, false));

            list.Add(Make("inet-cache", "旧版 IE 缓存", "浏览器缓存",
                "系统遗留的 INetCache 缓存目录。",
                new string[] { "%LOCALAPPDATA%\\Microsoft\\Windows\\INetCache" }, false, true, false));

            list.Add(Make("win-update", "Windows 更新下载缓存", "系统缓存",
                "已下载的更新包与交付优化缓存，删除后更新会重新下载。更新安装进行中请勿清理。",
                new string[]
                {
                    "{ROOT}Windows\\SoftwareDistribution\\Download",
                    "{ROOT}Windows\\SoftwareDistribution\\DeliveryOptimization"
                }, true, true, false));

            list.Add(Make("win-logs", "系统日志", "日志",
                "CBS / DISM / Windows Update 等诊断日志，删掉不影响系统运行。",
                new string[]
                {
                    "{ROOT}Windows\\Logs\\CBS",
                    "{ROOT}Windows\\Logs\\DISM",
                    "{ROOT}Windows\\Logs\\MoSetup",
                    "{ROOT}Windows\\Logs\\WindowsUpdate"
                }, true, true, false));

            list.Add(Make("wer", "崩溃报告与内存转储", "崩溃报告",
                "程序崩溃报告、蓝屏小内存转储。排查问题时才需要，留着即可删除。",
                new string[]
                {
                    "%LOCALAPPDATA%\\CrashDumps",
                    "{ROOT}ProgramData\\Microsoft\\Windows\\WER\\ReportArchive",
                    "{ROOT}ProgramData\\Microsoft\\Windows\\WER\\ReportQueue",
                    "{ROOT}Windows\\Minidump"
                }, true, true, false));

            CleanRule thumb = Make("thumb", "缩略图与图标缓存", "系统缓存",
                "资源管理器的缩略图/图标缓存，删除后会自动重建；被占用时会跳过。",
                new string[] { "%LOCALAPPDATA%\\Microsoft\\Windows\\Explorer" }, false, true, false);
            thumb.FileMask = "*cache_*.db";
            thumb.Recurse = false;
            list.Add(thumb);

            list.Add(Make("gpu-cache", "显卡着色器缓存", "系统缓存",
                "D3D / NVIDIA / AMD / Intel 着色器缓存，删掉后首次运行游戏会重新编译。",
                new string[]
                {
                    "%LOCALAPPDATA%\\D3DSCache",
                    "%LOCALAPPDATA%\\NVIDIA\\DXCache",
                    "%LOCALAPPDATA%\\NVIDIA\\GLCache",
                    "%LOCALAPPDATA%\\AMD\\DxCache",
                    "%LOCALAPPDATA%\\Intel\\ShaderCache"
                }, false, true, false));

            list.Add(Make("dev-cache", "开发者工具缓存", "开发者缓存",
                "npm / pip / NuGet / Yarn / VS Code 的下载与缓存，删掉后依赖会重新下载。",
                new string[]
                {
                    "%LOCALAPPDATA%\\npm-cache",
                    "%LOCALAPPDATA%\\pip\\Cache",
                    "%LOCALAPPDATA%\\NuGet\\v3-cache",
                    "%LOCALAPPDATA%\\Yarn\\Cache",
                    "%APPDATA%\\Code\\Cache",
                    "%APPDATA%\\Code\\CachedData",
                    "%APPDATA%\\Code\\CachedExtensionVSIXs"
                }, false, true, false));

            list.Add(Make("win-prefetch", "预读取文件", "系统缓存",
                "系统启动预读取缓存，删掉后下次开机会略微变慢。默认不勾选。",
                new string[] { "{ROOT}Windows\\Prefetch" }, true, false, false));

            list.Add(Make("root-temp", "各盘根目录 Temp 文件夹", "临时文件",
                "如 D:\\Temp、E:\\tmp 这类根目录下的临时文件夹，确认里面没有要留的东西再勾选。",
                new string[] { "{ROOT}Temp", "{ROOT}tmp" }, false, false, false));

            list.Add(Make("recycle", "回收站", "回收站",
                "清空所有固定盘的回收站。清空后里面被你删掉的文件无法恢复，默认不勾选。",
                new string[] { "{ROOT}$Recycle.Bin" }, true, false, true));

            return list;
        }

        private static CleanRule Make(string id, string name, string category, string description,
            string[] paths, bool needsAdmin, bool defaultChecked, bool dangerous)
        {
            var rule = new CleanRule();
            rule.Id = id;
            rule.Name = name;
            rule.Category = category;
            rule.Description = description;
            rule.NeedsAdmin = needsAdmin;
            rule.DefaultChecked = defaultChecked;
            rule.Dangerous = dangerous;
            foreach (string p in paths) rule.Paths.Add(p);
            return rule;
        }
    }
}
