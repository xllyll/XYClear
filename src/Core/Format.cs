using System;

namespace DiskCleaner.Core
{
    public static class Format
    {
        private static readonly string[] Units = new string[] { "B", "KB", "MB", "GB", "TB" };

        /// <summary>1234567890 → "1.15 GB"</summary>
        public static string Bytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < Units.Length - 1)
            {
                value /= 1024;
                unit++;
            }
            if (unit == 0) return string.Format("{0} {1}", (long)value, Units[unit]);
            return string.Format("{0:0.##} {1}", value, Units[unit]);
        }
    }
}
