using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace DiskCleaner.UI
{
    public static class MessageDialog
    {
        public static bool Confirm(Window owner, string title, string message, string detail, bool danger)
        {
            Window win = Build(owner, title, message, detail, danger, true);
            return win.ShowDialog() == true;
        }

        public static void Info(Window owner, string title, string message, string detail)
        {
            Build(owner, title, message, detail, false, false).ShowDialog();
        }

        private static Window Build(Window owner, string title, string message, string detail, bool danger, bool ask)
        {
            var win = new Window();
            win.Title = title;
            win.Width = 620;
            win.SizeToContent = SizeToContent.Height;
            win.ResizeMode = ResizeMode.NoResize;
            win.WindowStyle = WindowStyle.None;
            win.AllowsTransparency = false;
            win.WindowStartupLocation = owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            if (owner != null) win.Owner = owner;
            win.ShowInTaskbar = false;
            win.Background = Brush("#0E182C");
            win.Foreground = Brush("#E2E8F0");
            win.FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            win.FontSize = 13;

            var chrome = new WindowChrome();
            chrome.CaptionHeight = 0;
            chrome.GlassFrameThickness = new Thickness(0);
            chrome.ResizeBorderThickness = new Thickness(0);
            chrome.CornerRadius = new CornerRadius(0);
            chrome.UseAeroCaptionButtons = false;
            WindowChrome.SetWindowChrome(win, chrome);

            var outer = new Border();
            outer.Background = Brush("#0E182C");
            outer.BorderBrush = Brush("#2B3D5F");
            outer.BorderThickness = new Thickness(1);

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(44) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.Child = root;

            var titleBar = new Border();
            titleBar.Background = Brush("#111C33");
            titleBar.BorderBrush = Brush("#1E2B45");
            titleBar.BorderThickness = new Thickness(0, 0, 0, 1);
            titleBar.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e)
            {
                if (e.ChangedButton == MouseButton.Left) win.DragMove();
            };
            root.Children.Add(titleBar);

            var titleGrid = new Grid();
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            titleGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            titleBar.Child = titleGrid;

            var titlePanel = new StackPanel();
            titlePanel.Orientation = Orientation.Horizontal;
            titlePanel.VerticalAlignment = VerticalAlignment.Center;
            titlePanel.Margin = new Thickness(20, 0, 0, 0);
            var accent = new Border();
            accent.Width = 4;
            accent.Height = 16;
            accent.CornerRadius = new CornerRadius(2);
            accent.Background = Brush(danger ? "#FB7185" : "#22D3EE");
            accent.Margin = new Thickness(0, 0, 10, 0);
            titlePanel.Children.Add(accent);
            var titleBlock = Text(title, 13, "#E2E8F0");
            titleBlock.FontWeight = FontWeights.SemiBold;
            titleBlock.VerticalAlignment = VerticalAlignment.Center;
            titlePanel.Children.Add(titleBlock);
            titleGrid.Children.Add(titlePanel);

            Button close = MakeButton("×", false, false, true);
            close.Width = 44;
            close.Height = 43;
            close.MinWidth = 0;
            close.Padding = new Thickness(0);
            close.FontSize = 19;
            Grid.SetColumn(close, 1);
            close.Click += delegate(object sender, RoutedEventArgs e) { win.DialogResult = !ask ? (bool?)true : false; };
            titleGrid.Children.Add(close);

            var body = new StackPanel();
            body.Margin = new Thickness(24, 20, 24, 22);
            Grid.SetRow(body, 1);
            root.Children.Add(body);

            var messageBorder = new Border();
            messageBorder.Background = Brush(danger ? "#301B29" : "#12283A");
            messageBorder.BorderBrush = Brush(danger ? "#633044" : "#1D4254");
            messageBorder.BorderThickness = new Thickness(1);
            messageBorder.CornerRadius = new CornerRadius(9);
            messageBorder.Padding = new Thickness(14, 12, 14, 12);
            var messageBlock = Text(message, 13, danger ? "#FECDD3" : "#C6D4E8");
            messageBlock.TextWrapping = TextWrapping.Wrap;
            messageBlock.LineHeight = 21;
            messageBorder.Child = messageBlock;
            body.Children.Add(messageBorder);

            if (!string.IsNullOrEmpty(detail))
            {
                var detailBox = new TextBox();
                detailBox.Text = detail;
                detailBox.IsReadOnly = true;
                detailBox.TextWrapping = TextWrapping.Wrap;
                detailBox.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                detailBox.MaxHeight = 220;
                detailBox.Margin = new Thickness(0, 16, 0, 0);
                detailBox.Padding = new Thickness(12, 10, 12, 10);
                detailBox.Background = Brush("#0A1324");
                detailBox.Foreground = Brush("#C6D4E8");
                detailBox.BorderBrush = Brush("#24344F");
                detailBox.BorderThickness = new Thickness(1);
                detailBox.CaretBrush = Brushes.Transparent;
                detailBox.FontFamily = new FontFamily("Consolas, Microsoft YaHei UI");
                detailBox.FontSize = 12;
                detailBox.Style = DetailStyle();
                body.Children.Add(detailBox);
            }

            var buttons = new StackPanel();
            buttons.Orientation = Orientation.Horizontal;
            buttons.HorizontalAlignment = HorizontalAlignment.Right;
            buttons.Margin = new Thickness(0, 20, 0, 0);

            if (ask)
            {
                Button cancel = MakeButton("取消", false, false, false);
                cancel.Margin = new Thickness(0, 0, 10, 0);
                cancel.IsCancel = true;
                cancel.Click += delegate(object sender, RoutedEventArgs e) { win.DialogResult = false; };
                buttons.Children.Add(cancel);
            }

            Button ok = MakeButton(ask ? "确认删除" : "知道了", danger, !danger, false);
            ok.IsDefault = true;
            ok.Click += delegate(object sender, RoutedEventArgs e) { win.DialogResult = true; };
            buttons.Children.Add(ok);
            body.Children.Add(buttons);

            win.Content = outer;
            return win;
        }

        private static TextBlock Text(string value, double size, string color)
        {
            var block = new TextBlock();
            block.Text = value;
            block.FontSize = size;
            block.Foreground = Brush(color);
            return block;
        }

        private static Button MakeButton(string text, bool danger, bool primary, bool chrome)
        {
            var button = new Button();
            button.Content = text;
            button.Height = chrome ? 40 : 36;
            button.MinWidth = chrome ? 0 : 92;
            button.Padding = chrome ? new Thickness(0) : new Thickness(18, 0, 18, 0);
            button.Cursor = Cursors.Hand;
            button.Foreground = Brush(primary ? "#04121F" : "#E2E8F0");
            button.Background = Brush(danger ? "#E11D48" : primary ? "#22D3EE" : "#1B2A47");
            button.BorderBrush = Brush(danger ? "#FB7185" : primary ? "#67E8F9" : "#2B3D5F");
            button.BorderThickness = chrome ? new Thickness(0) : new Thickness(1);
            if (chrome)
            {
                button.Background = Brushes.Transparent;
                button.Foreground = Brush("#9FB3CF");
            }
            button.FontWeight = primary || danger ? FontWeights.SemiBold : FontWeights.Normal;
            button.Template = ButtonTemplate(chrome);
            WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            return button;
        }

        private static ControlTemplate ButtonTemplate(bool chrome)
        {
            var border = new FrameworkElementFactory(typeof(Border), "Bd");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(chrome ? 0 : 8));
            var content = new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            content.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            content.SetValue(ContentPresenter.MarginProperty, new TemplateBindingExtension(Button.PaddingProperty));
            border.AppendChild(content);

            var template = new ControlTemplate(typeof(Button));
            template.VisualTree = border;
            var hover = new Trigger { Property = Button.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Brush(chrome ? "#C42B3A" : "#2B3D5F"), "Bd"));
            hover.Setters.Add(new Setter(Button.ForegroundProperty, Brushes.White));
            template.Triggers.Add(hover);
            var pressed = new Trigger { Property = Button.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.OpacityProperty, 0.78, "Bd"));
            template.Triggers.Add(pressed);
            return template;
        }

        private static Style DetailStyle()
        {
            var border = new FrameworkElementFactory(typeof(Border), "Bd");
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(TextBox.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(TextBox.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(TextBox.BorderThicknessProperty));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            var viewer = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
            viewer.SetValue(ScrollViewer.MarginProperty, new TemplateBindingExtension(TextBox.PaddingProperty));
            border.AppendChild(viewer);
            var template = new ControlTemplate(typeof(TextBox));
            template.VisualTree = border;

            var style = new Style(typeof(TextBox));
            style.Setters.Add(new Setter(TextBox.TemplateProperty, template));
            return style;
        }

        private static Brush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        internal static Window CreatePreview()
        {
            return Build(null, "确认清理", "将永久删除下面这些内容，删除后无法恢复。\n部分项目需要管理员权限，当前权限下会被跳过。",
                "[开发者缓存] 开发者工具缓存    171402 个文件，4.38 GB\n[临时文件] 用户临时文件    30 个文件，36.28 MB\n[日志] 系统日志    11 个文件，4.92 MB\n\n合计：171458 个文件，约 4.44 GB\n仅删除 7 天之前的文件", true, true);
        }

        internal static void RenderPreview(string filePath)
        {
            Window win = CreatePreview();
            var root = (FrameworkElement)win.Content;
            root.Measure(new Size(win.Width, 800));
            root.Arrange(new Rect(0, 0, win.Width, root.DesiredSize.Height));
            root.UpdateLayout();
            var bitmap = new RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (FileStream stream = File.Create(filePath)) encoder.Save(stream);
        }
    }
}
