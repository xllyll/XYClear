using System;
using System.Collections.Generic;
using System.IO;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 删除前的最后一道闸。
    /// 1) 只允许删除「规则根目录之内」的文件，根目录本身永远不删；
    /// 2) 拒绝重解析点（符号链接 / 目录联接），避免顺着链接删到别处；
    /// 3) 自定义文件夹不允许指向盘根、系统目录和用户文档目录。
    /// </summary>
    public static class PathGuard
    {
        private static readonly object SyncRoot = new object();
        private static List<string> _protected;

        /// <summary>规范化成绝对路径，失败返回 null</summary>
        public static string Normalize(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return null;
            try
            {
                string full = Path.GetFullPath(path.Trim().Trim('"'));
                if (full.Length > 3) full = full.TrimEnd('\\', '/');
                return full;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>file 必须严格位于 root 之内（不能等于 root）</summary>
        public static bool IsUnder(string file, string root)
        {
            if (string.IsNullOrEmpty(file) || string.IsNullOrEmpty(root)) return false;
            if (file.Length <= root.Length) return false;
            if (!file.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return false;
            char c = file[root.Length];
            return c == '\\' || c == '/';
        }

        public static bool IsReparsePoint(FileSystemInfo info)
        {
            if (info == null) return false;
            try
            {
                return (info.Attributes & FileAttributes.ReparsePoint) == FileAttributes.ReparsePoint;
            }
            catch (Exception)
            {
                return true; // 属性读不到就当危险处理
            }
        }

        public static bool IsDriveRoot(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return true;
            string root = Path.GetPathRoot(fullPath);
            return !string.IsNullOrEmpty(root) && string.Equals(root, fullPath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>自定义文件夹的准入检查：系统关键目录与用户文档目录一律拒绝</summary>
        public static bool IsProtectedRoot(string path)
        {
            string full = Normalize(path);
            if (full == null) return true;
            if (IsDriveRoot(full)) return true;

            foreach (string p in ProtectedPaths())
            {
                if (string.Equals(full, p, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static List<string> ProtectedPaths()
        {
            if (_protected != null) return _protected;
            lock (SyncRoot)
            {
                if (_protected != null) return _protected;
                var list = new List<string>();

                string win = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                if (!string.IsNullOrEmpty(win)) list.Add(win);
                foreach (Environment.SpecialFolder folder in new Environment.SpecialFolder[]
                {
                    Environment.SpecialFolder.System,
                    Environment.SpecialFolder.SystemX86,
                    Environment.SpecialFolder.ProgramFiles,
                    Environment.SpecialFolder.ProgramFilesX86,
                    Environment.SpecialFolder.CommonProgramFiles,
                    Environment.SpecialFolder.CommonProgramFilesX86,
                    Environment.SpecialFolder.CommonApplicationData,
                    Environment.SpecialFolder.UserProfile,
                    Environment.SpecialFolder.Desktop,
                    Environment.SpecialFolder.DesktopDirectory,
                    Environment.SpecialFolder.MyDocuments,
                    Environment.SpecialFolder.MyPictures,
                    Environment.SpecialFolder.MyMusic,
                    Environment.SpecialFolder.MyVideos,
                    Environment.SpecialFolder.Favorites,
                    Environment.SpecialFolder.ApplicationData,
                    Environment.SpecialFolder.LocalApplicationData
                })
                {
                    string p = Environment.GetFolderPath(folder);
                    if (!string.IsNullOrEmpty(p)) list.Add(p);
                }

                // Downloads / OneDrive 不在 SpecialFolder 枚举里，单独拼
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                {
                    list.Add(Path.Combine(profile, "Downloads"));
                    list.Add(Path.Combine(profile, "OneDrive"));
                }

                // 每个固定盘上的系统目录
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                    string root = drive.RootDirectory.FullName;
                    list.Add(Path.Combine(root, "Windows"));
                    list.Add(Path.Combine(root, "Program Files"));
                    list.Add(Path.Combine(root, "Program Files (x86)"));
                    list.Add(Path.Combine(root, "ProgramData"));
                    list.Add(Path.Combine(root, "Users"));
                    list.Add(Path.Combine(root, "Boot"));
                    list.Add(Path.Combine(root, "Recovery"));
                    list.Add(Path.Combine(root, "System Volume Information"));
                }

                var normalized = new List<string>();
                foreach (string p in list)
                {
                    string n = Normalize(p);
                    if (n != null) normalized.Add(n);
                }
                _protected = normalized;
                return _protected;
            }
        }
    }
}
