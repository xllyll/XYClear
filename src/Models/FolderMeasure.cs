using System.Collections.Generic;

namespace DiskCleaner.Models
{
    public class FolderMeasure
    {
        public long Bytes { get; set; }
        public int Files { get; set; }
        public bool AccessDenied { get; set; }
        public Dictionary<string, long> ChildBytes { get; set; }
        public Dictionary<string, bool> ChildDenied { get; set; }

        public FolderMeasure()
        {
            ChildBytes = new Dictionary<string, long>();
            ChildDenied = new Dictionary<string, bool>();
        }
    }
}
