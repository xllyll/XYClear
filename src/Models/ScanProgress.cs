namespace DiskCleaner.Models
{
    /// <summary>
    /// 扫描/清理的进度快照，后台线程每处理一个目录就报一次。
    /// 每次都新建一个对象，界面线程拿到后不会被后台继续改写。
    /// </summary>
    public class ScanProgress
    {
        /// <summary>当前正在处理的目录</summary>
        public string Path { get; set; }

        /// <summary>当前规则名</summary>
        public string Label { get; set; }

        /// <summary>已经处理完的目录数 / 总数</summary>
        public int Done { get; set; }

        public int Total { get; set; }

        /// <summary>到目前为止累计命中的文件数与体积</summary>
        public long Files { get; set; }

        public long Bytes { get; set; }

        public double Percent
        {
            get { return Total > 0 ? Done * 100.0 / Total : 0; }
        }
    }
}
