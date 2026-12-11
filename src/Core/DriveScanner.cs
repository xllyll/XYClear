using System.Collections.Generic;
using System.IO;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    public static class DriveScanner
    {
        /// <summary>只取本机固定盘，光驱 / U 盘 / 网络盘一律不碰</summary>
        public static List<DriveUsage> GetFixedDrives()
        {
            var list = new List<DriveUsage>();
            foreach (DriveInfo drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed) continue;

                bool ready;
                try
                {
                    ready = drive.IsReady;
                }
                catch (IOException)
                {
                    continue;
                }
                if (!ready) continue;

                var usage = new DriveUsage();
                usage.Root = drive.RootDirectory.FullName;
                usage.Name = drive.Name.TrimEnd('\\');
                usage.TotalBytes = drive.TotalSize;
                usage.FreeBytes = drive.AvailableFreeSpace;
                list.Add(usage);
            }
            return list;
        }

        public static List<string> GetFixedDriveRoots()
        {
            var roots = new List<string>();
            foreach (DriveUsage usage in GetFixedDrives())
            {
                roots.Add(usage.Root);
            }
            return roots;
        }
    }
}
