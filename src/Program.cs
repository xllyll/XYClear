using System;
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
            MessageBox.Show("程序出错：" + e.Exception.Message, "XYClear",
                MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        }
    }
}
