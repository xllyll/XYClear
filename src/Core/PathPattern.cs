using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 把规则里的路径模式展开成真实存在的目录。
    /// 支持：%ENV% 环境变量、{ROOT}（每个固定盘根目录）、整段目录通配（*）。
    /// 不接受相对路径和 UNC 网络路径，避免扫到预期之外的位置。
    /// </summary>
    public static class PathPattern
    {
        public static List<string> Expand(string pattern, IList<string> driveRoots)
        {
            var results = new List<string>();
            if (string.IsNullOrWhiteSpace(pattern)) return results;

            string expanded = Environment.ExpandEnvironmentVariables(pattern.Trim().Trim('"'));
            if (expanded.IndexOf("{ROOT}", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (driveRoots == null) return results;
                foreach (string root in driveRoots)
                {
                    results.AddRange(ExpandCore(expanded.Replace("{ROOT}", root)));
                }
                return results;
            }
            return ExpandCore(expanded);
        }

        private static List<string> ExpandCore(string pattern)
        {
            var empty = new List<string>();
            string p = pattern.Replace('/', '\\');
            if (p.StartsWith("\\\\", StringComparison.Ordinal)) return empty; // 网络路径不碰

            string[] parts = p.Split(new char[] { '\\' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return empty;

            string first = parts[0];
            if (first.Length != 2 || first[1] != ':') return empty; // 必须是 X:\ 形式的绝对路径

            var frontier = new List<string> { first + "\\" };
            for (int i = 1; i < parts.Length; i++)
            {
                string segment = parts[i];
                var next = new List<string>();
                foreach (string dir in frontier)
                {
                    if (segment.IndexOf('*') >= 0)
                    {
                        string[] children;
                        try
                        {
                            children = Directory.GetDirectories(dir);
                        }
                        catch (Exception)
                        {
                            continue;
                        }
                        foreach (string child in children)
                        {
                            if (WildcardMatch(Path.GetFileName(child), segment)) next.Add(child);
                        }
                    }
                    else
                    {
                        string candidate = Path.Combine(dir, segment);
                        if (Directory.Exists(candidate)) next.Add(candidate);
                    }
                }
                if (next.Count == 0) return empty;
                frontier = next;
            }
            return frontier;
        }

        private static bool WildcardMatch(string name, string mask)
        {
            string rx = "^" + Regex.Escape(mask).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(name, rx, RegexOptions.IgnoreCase);
        }
    }
}
