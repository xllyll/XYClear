using System;
using System.IO;
using System.Text;
using DiskCleaner.Models;

namespace DiskCleaner.Core
{
    /// <summary>
    /// 清理操作日志：每个被删除/跳过的文件都落一行，方便事后核对删了什么。
    /// 日志写在 %LOCALAPPDATA%\DiskCleaner\logs\clean-日期-时间.log。
    /// </summary>
    public class CleanLogger : IDisposable
    {
        private StreamWriter _writer;
        private int _pending;

        public string FilePath { get; private set; }

        public static string LogDirectory
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "XYClear", "logs");
            }
        }

        public CleanLogger()
        {
            try
            {
                Directory.CreateDirectory(LogDirectory);
                FilePath = Path.Combine(LogDirectory, "clean-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
                _writer = new StreamWriter(FilePath, false, new UTF8Encoding(true));
                _writer.AutoFlush = false;
            }
            catch (Exception)
            {
                _writer = null;
                FilePath = null;
            }
        }

        public void Header(string text)
        {
            Write("==== " + text);
        }

        public void File(string path, long bytes)
        {
            Write("DEL  " + bytes.ToString() + "  " + path);
        }

        public void Skip(string path, string reason)
        {
            Write("SKIP " + reason + "  " + path);
        }

        public void Summary(CleanReport report)
        {
            if (report == null) return;
            Write(string.Format("==== 结束：删除 {0} 个文件，释放 {1}，占用跳过 {2}，失败 {3}，清理空目录 {4}，取消={5}",
                report.DeletedFiles, Format.Bytes(report.FreedBytes), report.SkippedLocked,
                report.Failed, report.RemovedDirs, report.Cancelled));
        }

        private void Write(string line)
        {
            if (_writer == null) return;
            try
            {
                _writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + "  " + line);
                _pending++;
                if (_pending >= 200)
                {
                    _writer.Flush();
                    _pending = 0;
                }
            }
            catch (Exception)
            {
                // 日志写不进去不能影响清理本身
            }
        }

        public void Dispose()
        {
            if (_writer == null) return;
            try
            {
                _writer.Flush();
                _writer.Close();
            }
            catch (Exception)
            {
            }
            _writer = null;
        }
    }
}
