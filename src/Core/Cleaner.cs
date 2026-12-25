using System;
using System.Collections.Generic;
using System.IO;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 真正干活的删除器。
    /// 每个文件都要同时满足：位于该条目根目录之内、不是重解析点、早于截止时间。
    /// 删不动的（被占用、无权限）一律跳过并计数，绝不抛给界面。
    /// </summary>
    public class Cleaner
    {
        private long _plannedFiles;
        private long _plannedBytes;
        private DateTime _lastReportAt = DateTime.MinValue;

        public CleanReport Clean(IList<ScanItem> items, int minAgeDays, CleanLogger log,
            Action<ScanProgress> progress, Func<bool> cancelled)
        {
            var report = new CleanReport();

            // 扫描结果就是待删清单，用它当分母算真实进度
            _plannedFiles = 0;
            _plannedBytes = 0;
            foreach (ScanItem planned in items)
            {
                _plannedFiles += planned.Files;
                _plannedBytes += planned.Bytes;
            }
            DateTime cutoff = DateTime.Now.AddDays(-minAgeDays);

            if (log != null)
            {
                log.Header(string.Format("开始清理：{0} 个目录，仅删早于 {1} 的文件",
                    items.Count, cutoff.ToString("yyyy-MM-dd HH:mm:ss")));
            }

            for (int i = 0; i < items.Count; i++)
            {
                if (IsCancelled(cancelled))
                {
                    report.Cancelled = true;
                    break;
                }

                ScanItem item = items[i];
                string root = PathGuard.Normalize(item.Path);
                if (root == null) continue;
                if (PathGuard.IsDriveRoot(root))
                {
                    if (log != null) log.Skip(root, "盘根目录，拒绝清理");
                    continue;
                }

                DirectoryInfo rootInfo;
                try
                {
                    rootInfo = new DirectoryInfo(root);
                }
                catch (Exception)
                {
                    continue;
                }
                if (!rootInfo.Exists) continue;
                if (PathGuard.IsReparsePoint(rootInfo))
                {
                    if (log != null) log.Skip(root, "重解析点，拒绝清理");
                    continue;
                }

                CleanRoot(root, item.Rule, cutoff, report, log, progress, i, items.Count, cancelled);
            }

            if (log != null) log.Summary(report);
            return report;
        }

        private static bool IsCancelled(Func<bool> cancelled)
        {
            return cancelled != null && cancelled();
        }

        private void ReportIfDue(string path, string label, int done, int total, CleanReport report,
            Action<ScanProgress> progress, bool force)
        {
            if (progress == null) return;
            DateTime now = DateTime.UtcNow;
            if (!force && (now - _lastReportAt).TotalMilliseconds < 100) return;
            _lastReportAt = now;

            var snapshot = new ScanProgress();
            snapshot.Path = path;
            snapshot.Label = label;
            snapshot.Done = done;
            snapshot.Total = total;
            snapshot.Files = report.DeletedFiles;
            snapshot.Bytes = report.FreedBytes;
            snapshot.PlannedFiles = _plannedFiles;
            snapshot.PlannedBytes = _plannedBytes;
            progress(snapshot);
        }

        private void CleanRoot(string root, CleanRule rule, DateTime cutoff, CleanReport report,
            CleanLogger log, Action<ScanProgress> progress, int done, int total, Func<bool> cancelled)
        {
            var visited = new List<string>();
            var stack = new Stack<string>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                if (IsCancelled(cancelled))
                {
                    report.Cancelled = true;
                    return;
                }

                string dir = stack.Pop();
                visited.Add(dir);
                ReportIfDue(dir, rule.Name, done, total, report, progress, true);

                string[] files;
                try
                {
                    files = Directory.GetFiles(dir, rule.FileMask);
                }
                catch (UnauthorizedAccessException)
                {
                    if (log != null) log.Skip(dir, "无权限读取目录");
                    continue;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string file in files)
                {
                    if (IsCancelled(cancelled))
                    {
                        report.Cancelled = true;
                        return;
                    }
                    DeleteFile(file, root, cutoff, report, log);
                    ReportIfDue(dir, rule.Name, done, total, report, progress, false);
                }

                if (!rule.Recurse) continue;

                string[] subDirs;
                try
                {
                    subDirs = Directory.GetDirectories(dir);
                }
                catch (UnauthorizedAccessException)
                {
                    if (log != null) log.Skip(dir, "无权限读取子目录");
                    continue;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string sub in subDirs)
                {
                    try
                    {
                        if (PathGuard.IsReparsePoint(new DirectoryInfo(sub)))
                        {
                            if (log != null) log.Skip(sub, "重解析点，跳过");
                            continue;
                        }
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    stack.Push(sub);
                }
            }

            // 顺手删掉已经空了的子目录；规则根目录本身永远保留
            for (int i = visited.Count - 1; i >= 0; i--)
            {
                string dir = visited[i];
                if (string.Equals(dir, root, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    if (Directory.GetFileSystemEntries(dir).Length == 0)
                    {
                        Directory.Delete(dir);
                        report.RemovedDirs++;
                    }
                }
                catch (Exception)
                {
                    // 目录删不掉不影响结果
                }
            }

            // 收尾再报一次，否则最后一个目录删完界面还停在删除前的数字
            ReportIfDue(root, rule.Name, done, total, report, progress, true);
        }

        private static void DeleteFile(string file, string root, DateTime cutoff, CleanReport report, CleanLogger log)
        {
            if (!PathGuard.IsUnder(file, root))
            {
                if (log != null) log.Skip(file, "越界，拒绝删除");
                return;
            }

            try
            {
                var info = new FileInfo(file);
                if (!info.Exists) return;
                if (PathGuard.IsReparsePoint(info))
                {
                    if (log != null) log.Skip(file, "重解析点，跳过");
                    return;
                }
                if (info.LastWriteTime >= cutoff) return;

                long size = info.Length;
                if ((info.Attributes & FileAttributes.ReadOnly) == FileAttributes.ReadOnly)
                {
                    info.Attributes = info.Attributes & ~FileAttributes.ReadOnly;
                }

                File.Delete(file);
                report.DeletedFiles++;
                report.FreedBytes += size;
                if (log != null) log.File(file, size);
            }
            catch (IOException)
            {
                report.SkippedLocked++;
                if (log != null) log.Skip(file, "被占用或已消失");
            }
            catch (UnauthorizedAccessException)
            {
                report.Failed++;
                report.Failures.Add(file);
                if (log != null) log.Skip(file, "无权限");
            }
            catch (Exception)
            {
                report.Failed++;
                report.Failures.Add(file);
                if (log != null) log.Skip(file, "删除失败");
            }
        }
    }
}
