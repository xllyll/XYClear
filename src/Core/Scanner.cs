using System;
using System.Collections.Generic;
using System.IO;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 只读扫描：统计每个规则目录下「早于截止时间」的文件数量与体积。
    /// 不删除任何东西，遇到没权限的目录如实记下来。
    /// </summary>
    public class Scanner
    {
        private sealed class Target
        {
            public CleanRule Rule;
            public string Root;
        }

        public List<ScanItem> Scan(IList<CleanRule> rules, int minAgeDays, IList<string> driveRoots,
            Action<ScanProgress> progress, Func<bool> cancelled)
        {
            var items = new List<ScanItem>();
            DateTime cutoff = DateTime.Now.AddDays(-minAgeDays);

            // 先把所有规则路径展开成实际目录，这样进度才有分母
            var targets = new List<Target>();
            foreach (CleanRule rule in rules)
            {
                foreach (string pattern in rule.Paths)
                {
                    foreach (string dir in PathPattern.Expand(pattern, driveRoots))
                    {
                        string root = PathGuard.Normalize(dir);
                        if (root == null) continue;
                        if (driveRoots != null && driveRoots.Count > 0 && !IsUnderAny(root, driveRoots)) continue;
                        var target = new Target();
                        target.Rule = rule;
                        target.Root = root;
                        targets.Add(target);
                    }
                }
            }

            long filesSoFar = 0;
            long bytesSoFar = 0;

            for (int i = 0; i < targets.Count; i++)
            {
                if (IsCancelled(cancelled)) return items;

                Target target = targets[i];
                var item = new ScanItem();
                item.Rule = target.Rule;
                item.Path = target.Root;
                ScanRoot(target.Root, target.Rule, cutoff, item, progress,
                    i, targets.Count, filesSoFar, bytesSoFar, cancelled);

                if (item.AccessDenied && item.Files > 0) item.Status = "部分可清理·无权限";
                else if (item.AccessDenied) item.Status = "无权限（需管理员）";
                else if (item.Files == 0) item.Status = "无可清理文件";
                else item.Status = "可清理";

                filesSoFar += item.Files;
                bytesSoFar += item.Bytes;
                items.Add(item);
            }

            items.Sort(delegate(ScanItem a, ScanItem b) { return b.Bytes.CompareTo(a.Bytes); });
            return items;
        }

        private static bool IsCancelled(Func<bool> cancelled)
        {
            return cancelled != null && cancelled();
        }

        private static bool IsUnderAny(string path, IList<string> roots)
        {
            foreach (string root in roots)
            {
                string normalized = PathGuard.Normalize(root);
                if (normalized == null) continue;
                // 盘根自带尾反斜杠（C:\），IsUnder 要求 root 不以分隔符结尾
                normalized = normalized.TrimEnd('\\', '/');
                if (normalized.Length > 0 && PathGuard.IsUnder(path, normalized)) return true;
            }
            return false;
        }

        private static ScanProgress Report(string path, string label, int done, int total, long files, long bytes)
        {
            var snapshot = new ScanProgress();
            snapshot.Path = path;
            snapshot.Label = label;
            snapshot.Done = done;
            snapshot.Total = total;
            snapshot.Files = files;
            snapshot.Bytes = bytes;
            return snapshot;
        }

        private void ScanRoot(string root, CleanRule rule, DateTime cutoff, ScanItem item,
            Action<ScanProgress> progress, int done, int total, long baseFiles, long baseBytes,
            Func<bool> cancelled)
        {
            try
            {
                var rootInfo = new DirectoryInfo(root);
                if (!rootInfo.Exists) return;
                if (PathGuard.IsReparsePoint(rootInfo)) return; // 规则根本身是链接就不碰
            }
            catch (Exception)
            {
                return;
            }

            var stack = new Stack<string>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                if (IsCancelled(cancelled)) return;
                string dir = stack.Pop();
                if (progress != null)
                {
                    progress(Report(dir, rule.Name, done, total, baseFiles + item.Files, baseBytes + item.Bytes));
                }

                string[] files;
                try
                {
                    files = Directory.GetFiles(dir, rule.FileMask);
                }
                catch (UnauthorizedAccessException)
                {
                    item.AccessDenied = true;
                    continue;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string file in files)
                {
                    if (IsCancelled(cancelled)) return;
                    if (!PathGuard.IsUnder(file, root)) continue;
                    try
                    {
                        var info = new FileInfo(file);
                        if (PathGuard.IsReparsePoint(info)) continue;
                        if (info.LastWriteTime >= cutoff) continue;
                        item.Bytes += info.Length;
                        item.Files++;
                    }
                    catch (Exception)
                    {
                        // 单个文件读不到属性就跳过，不影响整体扫描
                    }
                }

                if (!rule.Recurse) continue;

                string[] subDirs;
                try
                {
                    subDirs = Directory.GetDirectories(dir);
                }
                catch (UnauthorizedAccessException)
                {
                    item.AccessDenied = true;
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
                        if (PathGuard.IsReparsePoint(new DirectoryInfo(sub))) continue;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    stack.Push(sub);
                }
            }
        }
    }
}
