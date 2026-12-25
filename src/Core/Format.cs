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

        /// <summary>剩余秒数 → "2 分 10 秒"，估不出来时返回 null</summary>
        public static string Duration(double seconds)
        {
            if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds < 0) return null;
            if (seconds < 1) return "不到 1 秒";

            long total = (long)Math.Round(seconds);
            long hours = total / 3600;
            long minutes = (total % 3600) / 60;
            long rest = total % 60;
            if (hours > 0) return string.Format("{0} 小时 {1} 分", hours, minutes);
            if (minutes > 0) return string.Format("{0} 分 {1} 秒", minutes, rest);
            return string.Format("{0} 秒", rest);
        }
    }
}
