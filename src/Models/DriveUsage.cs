using System.Collections.Generic;

namespace DiskCleaner.Models
{
    /// <summary>一块固定磁盘的容量信息</summary>
    public class DriveUsage
    {
        public string Root { get; set; }
        public string Name { get; set; }
        public long TotalBytes { get; set; }
        public long FreeBytes { get; set; }

        public long UsedBytes { get { return TotalBytes - FreeBytes; } }
    }

    /// <summary>一次清理的统计结果</summary>
    public class CleanReport
    {
        public int DeletedFiles { get; set; }
        public long FreedBytes { get; set; }
        public int SkippedLocked { get; set; }
        public int Failed { get; set; }
        public int RemovedDirs { get; set; }
        public bool Cancelled { get; set; }
        public IList<string> Failures { get; set; }

        public CleanReport()
        {
            Failures = new List<string>();
        }
    }
}
