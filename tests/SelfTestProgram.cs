using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using DiskCleaner.Core;
using DiskCleaner.Models;
using DiskCleaner.UI;

namespace DiskCleaner.Tests
{
    /// <summary>
    /// 控制台自检：只在临时目录里建沙箱验证扫描/删除/守卫逻辑，
    /// 顺带把界面解析一遍，绝不碰真实的系统垃圾。
    /// </summary>
    internal static class SelfTestProgram
    {
        private static int _failed;

        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (Exception)
            {
            }

            Console.WriteLine("== 磁盘清理工具自检 ==");
            TestPathGuard();
            TestPattern();
            TestScanAndClean();
            TestLogger();
            TestFolderExplorer();
            TestDriveRing();
            TestUiSmoke();
            TestCleanProgress();

            if (args.Length >= 2 && args[0] == "--shot")
            {
                Shot(args[1]);
            }

            if (args.Length >= 1 && args[0] == "--scan")
            {
                ScanRepro();
            }

            Console.WriteLine(_failed == 0 ? "== 全部通过 ==" : "== 失败 " + _failed + " 项 ==");
            return _failed == 0 ? 0 : 1;
        }

        private static void Check(bool ok, string name, string detail)
        {
            if (ok)
            {
                Console.WriteLine("  [PASS] " + name);
            }
            else
            {
                _failed++;
                Console.WriteLine("  [FAIL] " + name + "  → " + detail);
            }
        }

        private static void TestPathGuard()
        {
            Console.WriteLine("[1] 路径守卫");
            Check(PathGuard.IsUnder(@"C:\a\b\c.txt", @"C:\a"), "允许根目录内的文件", "");
            Check(!PathGuard.IsUnder(@"C:\a", @"C:\a"), "拒绝根目录本身", "");
            Check(!PathGuard.IsUnder(@"C:\ab\c.txt", @"C:\a"), "拒绝前缀相似的兄弟目录", "");
            Check(PathGuard.Normalize(@"C:\a\..\b\") == @"C:\b", "规范化 .. 跳转",
                PathGuard.Normalize(@"C:\a\..\b\"));
            Check(PathGuard.IsDriveRoot(@"C:\"), "识别盘根目录", "");
            Check(PathGuard.IsProtectedRoot(@"C:\"), "拒绝盘根目录", "");
            Check(PathGuard.IsProtectedRoot(Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
                "拒绝 Windows 目录", "");
            Check(PathGuard.IsProtectedRoot(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)),
                "拒绝我的文档", "");
            Check(!PathGuard.IsProtectedRoot(Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp")),
                "允许 Temp 这类子目录", "");
        }

        private static void TestPattern()
        {
            Console.WriteLine("[2] 路径展开");
            List<string> roots = DriveScanner.GetFixedDriveRoots();
            Console.WriteLine("  固定盘：" + string.Join(" ", roots.ToArray()));

            List<string> temp = PathPattern.Expand("%TEMP%", roots);
            Check(temp.Count > 0 && Directory.Exists(temp[0]), "展开 %TEMP%", temp.Count.ToString());
            Check(PathPattern.Expand("相对路径\\Temp", roots).Count == 0, "拒绝相对路径", "");
            Check(PathPattern.Expand("\\\\server\\share\\x", roots).Count == 0, "拒绝网络路径", "");
            Check(PathPattern.Expand(@"C:\不存在的目录\abc", roots).Count == 0, "不存在的目录返回空", "");

            string sandbox = Path.Combine(Path.GetTempPath(), "DiskCleanerPattern-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(sandbox, "profiles", "p1", "Cache"));
                Directory.CreateDirectory(Path.Combine(sandbox, "profiles", "p2", "Cache"));
                List<string> expanded = PathPattern.Expand(Path.Combine(sandbox, "profiles", "*", "Cache"), roots);
                Check(expanded.Count == 2, "通配目录展开出 2 个", expanded.Count.ToString());
            }
            finally
            {
                TryDeleteTree(sandbox);
            }
        }

        private static void TestScanAndClean()
        {
            Console.WriteLine("[3] 扫描与删除（沙箱）");
            string sandbox = Path.Combine(Path.GetTempPath(), "DiskCleanerSelfTest-" + Guid.NewGuid().ToString("N"));
            string junk = Path.Combine(sandbox, "junk");
            string sub = Path.Combine(junk, "sub");
            string keep = Path.Combine(sandbox, "keep");
            string outside = Path.Combine(sandbox, "outside");
            string link = Path.Combine(junk, "link");

            FileStream lockStream = null;
            try
            {
                Directory.CreateDirectory(sub);
                Directory.CreateDirectory(keep);
                Directory.CreateDirectory(outside);

                string old1 = Path.Combine(junk, "old1.tmp");
                string old2 = Path.Combine(sub, "old2.log");
                string fresh = Path.Combine(junk, "fresh.txt");
                string locked = Path.Combine(junk, "locked.bin");
                string important = Path.Combine(keep, "important.txt");
                string secret = Path.Combine(outside, "secret.txt");

                WriteFile(old1, 1024, 30);
                WriteFile(old2, 2048, 30);
                WriteFile(fresh, 512, 0);
                WriteFile(locked, 4096, 30);
                WriteFile(important, 128, 30);
                WriteFile(secret, 256, 30);

                bool junction = TryCreateJunction(link, outside);
                if (!junction) Console.WriteLine("  （未能创建目录联接，跳过链接穿透检查）");

                try
                {
                    lockStream = new FileStream(locked, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
                }
                catch (Exception ex)
                {
                    Console.WriteLine("  无法锁定文件：" + ex.Message);
                }

                var rule = new CleanRule();
                rule.Id = "selftest";
                rule.Name = "自检";
                rule.Category = "测试";
                rule.Paths.Add(junk);
                var rules = new List<CleanRule>();
                rules.Add(rule);

                var scanner = new Scanner();
                List<ScanItem> items = scanner.Scan(rules, 7, null, null, null);
                Check(items.Count == 1, "扫描返回 1 个条目", items.Count.ToString());
                if (items.Count == 1)
                {
                    ScanItem item = items[0];
                    Check(item.Files == 3, "只统计早于 7 天的文件（应为 3）", item.Files.ToString());
                    Check(item.Bytes == 1024 + 2048 + 4096, "体积统计正确", item.Bytes.ToString());
                    Check(!item.AccessDenied, "沙箱内没有权限问题", "");
                }

                var scopedRoots = new List<string>();
                scopedRoots.Add(Path.GetPathRoot(junk));
                List<ScanItem> scoped = scanner.Scan(rules, 7, scopedRoots, null, null);
                Check(scoped.Count == 1, "盘根过滤后仍扫到沙箱", scoped.Count.ToString());
                var otherRoots = new List<string>();
                otherRoots.Add("Z:\\");
                Check(scanner.Scan(rules, 7, otherRoots, null, null).Count == 0, "其他盘根过滤排除沙箱", "");

                var cleaner = new Cleaner();
                CleanReport report = cleaner.Clean(items, 7, null, null, null);
                Check(report.DeletedFiles == 2, "删除 2 个旧文件", report.DeletedFiles.ToString());
                Check(report.FreedBytes == 3072, "释放体积正确", report.FreedBytes.ToString());
                Check(report.SkippedLocked == 1, "占用中的文件被跳过", report.SkippedLocked.ToString());
                Check(!File.Exists(old1) && !File.Exists(old2), "旧文件已删除", "");
                Check(File.Exists(fresh), "新文件保留", "");
                Check(File.Exists(locked), "占用中的文件保留", "");
                Check(File.Exists(important), "规则外的文件保留", "");
                Check(File.Exists(secret), "链接指向的外部文件保留", "");
                Check(Directory.Exists(junk), "规则根目录保留", "");
                Check(!Directory.Exists(sub), "空子目录被清理", "");
            }
            finally
            {
                if (lockStream != null)
                {
                    lockStream.Close();
                    lockStream.Dispose();
                }
                RemoveJunction(link);
                TryDeleteTree(sandbox);
            }
        }

        private static void TestLogger()
        {
            Console.WriteLine("[4] 清理日志");
            string sandbox = Path.Combine(Path.GetTempPath(), "DiskCleanerLog-" + Guid.NewGuid().ToString("N"));
            string logPath = null;
            try
            {
                Directory.CreateDirectory(sandbox);
                string old = Path.Combine(sandbox, "old.tmp");
                WriteFile(old, 512, 30);

                var rule = new CleanRule();
                rule.Id = "logtest";
                rule.Name = "日志自检";
                rule.Category = "测试";
                rule.Paths.Add(sandbox);
                var rules = new List<CleanRule>();
                rules.Add(rule);

                var scanner = new Scanner();
                List<ScanItem> items = scanner.Scan(rules, 7, null, null, null);

                CleanReport report;
                using (var logger = new CleanLogger())
                {
                    logPath = logger.FilePath;
                    report = new Cleaner().Clean(items, 7, logger, null, null);
                }

                Check(report.DeletedFiles == 1, "带日志时同样删除 1 个文件", report.DeletedFiles.ToString());
                Check(logPath != null && File.Exists(logPath), "日志文件已生成", logPath ?? "null");
                if (logPath != null && File.Exists(logPath))
                {
                    string text = File.ReadAllText(logPath, Encoding.UTF8);
                    Check(text.Contains("DEL") && text.Contains("old.tmp"), "日志记录了被删文件", "");
                    Check(text.Contains("结束：删除 1 个文件"), "日志写入了汇总", "");
                }
            }
            finally
            {
                TryDeleteTree(sandbox);
                if (logPath != null)
                {
                    try
                    {
                        File.Delete(logPath);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
        }

        private static void TestFolderExplorer()
        {
            Console.WriteLine("[5] 文件夹树占用统计（沙箱）");
            string sandbox = Path.Combine(Path.GetTempPath(), "DiskCleanerTree-" + Guid.NewGuid().ToString("N"));
            try
            {
                string a = Path.Combine(sandbox, "a");
                string b = Path.Combine(sandbox, "b");
                string c = Path.Combine(b, "c");
                Directory.CreateDirectory(a);
                Directory.CreateDirectory(c);
                WriteFile(Path.Combine(a, "one.bin"), 1024, 0);
                WriteFile(Path.Combine(c, "two.bin"), 2048, 0);
                WriteFile(Path.Combine(b, "three.bin"), 512, 0);

                FolderMeasure measure = FolderExplorer.Measure(sandbox, null, null);
                Check(measure.Bytes == 3584, "递归统计总体积", measure.Bytes.ToString());
                Check(measure.Files == 3, "递归统计文件数", measure.Files.ToString());
                Check(measure.ChildBytes[PathGuard.Normalize(a)] == 1024, "直接子目录 a 体积", "");
                Check(measure.ChildBytes[PathGuard.Normalize(b)] == 2560, "直接子目录 b 含后代体积", "");
                Check(FolderExplorer.GetChildDirectories(sandbox).Count == 2, "只列出直接子目录", "");
            }
            finally
            {
                TryDeleteTree(sandbox);
            }
        }

        private static void TestDriveRing()
        {
            Console.WriteLine("[6] 磁盘环形比例");
            var usage = new DriveUsage();
            usage.Root = @"Z:\";
            usage.Name = "Z:";
            usage.TotalBytes = 1000;
            usage.FreeBytes = 750;
            DriveVm vm = DriveVm.From(usage);
            double expected = 2 * Math.PI * DriveVm.RingRadius * 0.25 / DriveVm.RingStroke;
            Check(Math.Abs(vm.RingDash[0] - expected) < 0.001, "环形进度按描边宽度换算", vm.RingDash[0].ToString());
            Check(!vm.IsLowUsage, "25% 占用不触发红色", "");

            usage.FreeBytes = 950;
            DriveVm low = DriveVm.From(usage);
            Check(low.IsLowUsage, "低于 10% 占用触发红色", "");
        }

        private static void TestUiSmoke()
        {
            Console.WriteLine("[7] 界面冒烟");
            try
            {
                Window win = MainWindowController.CreateWindow();
                var controller = win.Tag as MainWindowController;
                Check(controller != null, "控制器已挂载", "");
                if (controller == null) return;
                Check(win.Title == "XYClear", "软件名称已更新为 XYClear", win.Title);
                Check(win.Icon != null, "窗口图标已加载", "");
                Check(win.WindowStyle == WindowStyle.None, "主窗口使用深色自定义标题栏", "");

                Window preview = MessageDialog.CreatePreview();
                var previewRoot = preview.Content as FrameworkElement;
                Check(previewRoot != null && preview.WindowStyle == WindowStyle.None,
                    "确认弹窗使用深色自定义标题栏", "");

                Console.WriteLine(controller.SmokeTest());
                Check(true, "界面解析、绑定与布局", "");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [FAIL] 界面冒烟：" + ex);
            }
        }

        /// <summary>把界面渲染成 PNG，不依赖屏幕是否点亮/解锁</summary>
        private static void Shot(string directory)
        {
            Console.WriteLine("[截图] 输出到 " + directory);
            try
            {
                Directory.CreateDirectory(directory);
                Window win = MainWindowController.CreateWindow();
                var controller = win.Tag as MainWindowController;
                controller.SmokeTest();
                controller.RenderTo(Path.Combine(directory, "idle.png"));

                controller.ShowFakeBusy();
                controller.RenderTo(Path.Combine(directory, "busy.png"));

                controller.ShowTreePreview();
                controller.RenderTo(Path.Combine(directory, "tree.png"));

                MessageDialog.RenderPreview(Path.Combine(directory, "confirm.png"));
                Console.WriteLine("  [PASS] 已生成 idle.png / busy.png / tree.png / confirm.png");
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [FAIL] 截图：" + ex);
            }
        }

        /// <summary>复现真实扫描：布局让绑定生效后跑一次 StartScan 并泵消息</summary>
        private static void ScanRepro()
        {
            Console.WriteLine("[复现] 真实扫描流程");
            try
            {
                Window win = MainWindowController.CreateWindow();
                var controller = win.Tag as MainWindowController;
                var root = win.Content as FrameworkElement;
                root.Measure(new Size(1100, 740));
                root.Arrange(new Rect(0, 0, 1100, 740));
                root.UpdateLayout();
                Console.WriteLine("  " + controller.DebugRunScan(60000));
            }
            catch (Exception ex)
            {
                _failed++;
                Console.WriteLine("  [FAIL] 扫描复现：" + ex);
            }
        }

        private static void TestCleanProgress()
        {
            Console.WriteLine("[8] 清理进度（沙箱）");
            string sandbox = Path.Combine(Path.GetTempPath(), "DiskCleanerProgress-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(sandbox);
                for (int i = 0; i < 40; i++) WriteFile(Path.Combine(sandbox, "f" + i + ".tmp"), 1024, 30);

                var rule = new CleanRule();
                rule.Id = "progress";
                rule.Name = "进度自检";
                rule.Category = "测试";
                rule.Paths.Add(sandbox);
                var rules = new List<CleanRule>();
                rules.Add(rule);

                List<ScanItem> items = new Scanner().Scan(rules, 7, null, null, null);
                Check(items.Count == 1 && items[0].Files == 40, "沙箱里扫到 40 个文件",
                    items.Count == 0 ? "0" : items[0].Files.ToString());

                var snapshots = new List<ScanProgress>();
                CleanReport report = new Cleaner().Clean(items, 7, null,
                    delegate(ScanProgress p) { snapshots.Add(p); }, null);

                Check(report.DeletedFiles == 40, "删除 40 个文件", report.DeletedFiles.ToString());
                Check(snapshots.Count > 0, "清理过程中上报了进度", snapshots.Count.ToString());

                bool plannedOk = true;
                bool monotonic = true;
                double last = -1;
                foreach (ScanProgress snapshot in snapshots)
                {
                    if (snapshot.PlannedFiles != 40 || snapshot.PlannedBytes != 40 * 1024) plannedOk = false;
                    if (snapshot.Percent < last) monotonic = false;
                    last = snapshot.Percent;
                }
                Check(plannedOk, "进度快照带着待删总量", "");
                Check(monotonic, "百分比只增不减", "");
                Check(last > 0 && last <= 100, "百分比落在 0~100", last.ToString());

                Check(Format.Duration(0.4) == "不到 1 秒", "不足 1 秒的剩余时间", Format.Duration(0.4));
                Check(Format.Duration(75) == "1 分 15 秒", "分钟格式的剩余时间", Format.Duration(75));
                Check(Format.Duration(3725) == "1 小时 2 分", "小时格式的剩余时间", Format.Duration(3725));
                Check(Format.Duration(double.NaN) == null, "估不出来时不显示剩余时间", "");
            }
            finally
            {
                TryDeleteTree(sandbox);
            }
        }

        private static void WriteFile(string path, int size, int ageDays)
        {
            var data = new byte[size];
            for (int i = 0; i < size; i++) data[i] = (byte)(i % 251);
            File.WriteAllBytes(path, data);
            if (ageDays > 0) File.SetLastWriteTime(path, DateTime.Now.AddDays(-ageDays));
        }

        private static bool TryCreateJunction(string link, string target)
        {
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process process = Process.Start(psi))
                {
                    process.WaitForExit(15000);
                    return process.ExitCode == 0;
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RemoveJunction(string link)
        {
            try
            {
                if (!Directory.Exists(link)) return;
                var psi = new ProcessStartInfo("cmd.exe", "/c rmdir \"" + link + "\"");
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process process = Process.Start(psi))
                {
                    process.WaitForExit(15000);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void TryDeleteTree(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
            }
            catch (Exception ex)
            {
                Console.WriteLine("  清理沙箱失败：" + ex.Message);
            }
        }
    }
}
