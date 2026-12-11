using System;
using System.Collections.Generic;
using System.IO;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    /// <summary>只读文件夹浏览：列出直接子目录，并按需统计占用体积，不跟随链接。</summary>
    public static class FolderExplorer
    {
        private sealed class Frame
        {
            public string Dir;
            public string ChildRoot;
        }

        public static List<string> GetChildDirectories(string path)
        {
            var list = new List<string>();
            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(path);
            }
            catch (Exception)
            {
                return list;
            }
            foreach (string dir in dirs)
            {
                string normalized = PathGuard.Normalize(dir);
                if (normalized == null) continue;
                try
                {
                    if (PathGuard.IsReparsePoint(new DirectoryInfo(normalized))) continue;
                }
                catch (Exception)
                {
                    continue;
                }
                list.Add(normalized);
            }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static FolderMeasure Measure(string path, Func<bool> cancelled, Action<string> progress)
        {
            var result = new FolderMeasure();
            string root = PathGuard.Normalize(path);
            if (root == null) return result;

            try
            {
                if (PathGuard.IsReparsePoint(new DirectoryInfo(root))) return result;
            }
            catch (Exception)
            {
                return result;
            }

            List<string> children = GetChildDirectories(root);
            foreach (string child in children)
            {
                result.ChildBytes[child] = 0;
                result.ChildDenied[child] = false;
            }

            var stack = new Stack<Frame>();
            stack.Push(new Frame { Dir = root, ChildRoot = null });

            while (stack.Count > 0)
            {
                if (cancelled != null && cancelled()) return result;
                Frame frame = stack.Pop();
                if (progress != null) progress(frame.Dir);

                string[] files;
                try
                {
                    files = Directory.GetFiles(frame.Dir);
                }
                catch (UnauthorizedAccessException)
                {
                    MarkDenied(result, frame.ChildRoot);
                    continue;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string file in files)
                {
                    if (cancelled != null && cancelled()) return result;
                    try
                    {
                        var info = new FileInfo(file);
                        if (PathGuard.IsReparsePoint(info)) continue;
                        long length = info.Length;
                        result.Bytes += length;
                        result.Files++;
                        if (frame.ChildRoot != null) result.ChildBytes[frame.ChildRoot] += length;
                    }
                    catch (Exception)
                    {
                    }
                }

                string[] subDirs;
                try
                {
                    subDirs = Directory.GetDirectories(frame.Dir);
                }
                catch (UnauthorizedAccessException)
                {
                    MarkDenied(result, frame.ChildRoot);
                    continue;
                }
                catch (Exception)
                {
                    continue;
                }

                foreach (string sub in subDirs)
                {
                    string normalized = PathGuard.Normalize(sub);
                    if (normalized == null) continue;
                    try
                    {
                        if (PathGuard.IsReparsePoint(new DirectoryInfo(normalized))) continue;
                    }
                    catch (Exception)
                    {
                        continue;
                    }
                    stack.Push(new Frame
                    {
                        Dir = normalized,
                        ChildRoot = frame.ChildRoot ?? normalized
                    });
                }
            }

            return result;
        }

        private static void MarkDenied(FolderMeasure result, string childRoot)
        {
            if (childRoot == null) result.AccessDenied = true;
            else result.ChildDenied[childRoot] = true;
        }
    }
}
