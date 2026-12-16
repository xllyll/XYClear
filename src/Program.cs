using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using DiskCleaner.UI;

namespace DiskCleaner
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            var app = new Application();
            app.DispatcherUnhandledException += OnDispatcherUnhandledException;

            Window win = MainWindowController.CreateWindow();
            app.Run(win);
        }

        private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "XYClear", "logs");
                Directory.CreateDirectory(dir);
                File.AppendAllText(Path.Combine(dir, "crash.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + e.Exception + "\n\n");
            }
            catch (Exception)
            {
            }
            MessageBox.Show("程序出错：" + e.Exception.Message, "XYClear",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
