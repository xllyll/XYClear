namespace DiskCleaner.Models
{
    /// <summary>扫描结果的一行：一个规则展开后的单个真实目录</summary>
    public class ScanItem
    {
        public CleanRule Rule { get; set; }
        public string Path { get; set; }
        public long Bytes { get; set; }
        public int Files { get; set; }
        public string Status { get; set; }

        /// <summary>扫描时遇到过拒绝访问，清理时大概率也删不动</summary>
        public bool AccessDenied { get; set; }
    }
}
