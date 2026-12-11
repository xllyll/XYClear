using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;
using DiskCleaner.Core;
using DiskCleaner.Models;

namespace DiskCleaner.UI
{
    /// <summary>规则列表的一行：勾选状态 + 扫描出的体积</summary>
    public class RuleVm : INotifyPropertyChanged
    {
        private bool _isChecked;
        private string _sizeText = "未扫描";

        public CleanRule Rule { get; private set; }

        public RuleVm(CleanRule rule)
        {
            Rule = rule;
            _isChecked = rule.DefaultChecked;
        }

        public bool IsChecked
        {
            get { return _isChecked; }
            set
            {
                if (_isChecked == value) return;
                _isChecked = value;
                OnPropertyChanged("IsChecked");
            }
        }

        public string SizeText
        {
            get { return _sizeText; }
            set
            {
                if (_sizeText == value) return;
                _sizeText = value;
                OnPropertyChanged("SizeText");
            }
        }

        public string Name { get { return Rule.Name; } }
        public string Description { get { return Rule.Description; } }
        public string Category { get { return Rule.Category; } }
        public bool NeedsAdmin { get { return Rule.NeedsAdmin; } }
        public bool IsCustom { get { return Rule.IsCustom; } }
        public string AdminText { get { return "需管理员"; } }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>扫描明细表的一行</summary>
    public class ScanRowVm
    {
        public string Category { get; set; }
        public string RuleName { get; set; }
        public string Path { get; set; }
        public string FilesText { get; set; }
        public string SizeText { get; set; }
        public string Status { get; set; }
        public bool IsWarning { get; set; }
        public Brush StatusBrush { get; set; }

        private static readonly Brush Ok = Frozen("#34D399");
        private static readonly Brush Warn = Frozen("#FBBF24");
        private static readonly Brush Bad = Frozen("#FB7185");
        private static readonly Brush Idle = Frozen("#64748B");

        private static Brush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        public static ScanRowVm From(ScanItem item)
        {
            var row = new ScanRowVm();
            row.Category = item.Rule.Category;
            row.RuleName = item.Rule.Name;
            row.Path = item.Path;
            row.FilesText = item.Files.ToString();
            row.SizeText = Format.Bytes(item.Bytes);
            row.Status = item.Status;
            row.IsWarning = item.AccessDenied;
            row.StatusBrush = item.Status == "可清理" ? Ok
                : item.Status.StartsWith("部分") ? Warn
                : item.Status.StartsWith("无权限") ? Bad
                : Idle;
            return row;
        }
    }

    /// <summary>顶部磁盘卡片：环形占用率 + 两行容量文字</summary>
    public class DriveVm : INotifyPropertyChanged
    {
        public const double RingRadius = 34.5;
        public const double RingStroke = 7;

        private static readonly Brush NormalRing = MakeRingBrush();
        private static readonly Brush LowRing = Frozen("#FB7185");
        private static readonly Brush NormalText = Frozen("#E2E8F0");
        private static readonly Brush LowText = Frozen("#FB7185");

        private bool _isSelected;

        public string Name { get; set; }
        public string Root { get; set; }
        public double UsedPercent { get; set; }
        public string PercentText { get; set; }
        public string UsedText { get; set; }
        public string FreeText { get; set; }
        public DoubleCollection RingDash { get; set; }
        public Brush RingBrush { get; set; }
        public Brush PercentBrush { get; set; }
        public Visibility RingVisibility { get; set; }
        public bool IsLowUsage { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged("IsSelected");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        public static DriveVm From(DriveUsage usage)
        {
            var vm = new DriveVm();
            vm.Name = usage.Name;
            vm.Root = usage.Root;
            double total = usage.TotalBytes > 0 ? usage.TotalBytes : 1;
            double ratio = usage.UsedBytes / total;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            vm.UsedPercent = ratio * 100.0;
            vm.IsLowUsage = vm.UsedPercent < 10;
            vm.PercentText = ((int)Math.Round(vm.UsedPercent)).ToString() + "%";
            vm.UsedText = string.Format("已用 {0} / 共 {1}", Format.Bytes(usage.UsedBytes), Format.Bytes(usage.TotalBytes));
            vm.FreeText = "可用 " + Format.Bytes(usage.FreeBytes);
            vm.RingBrush = vm.IsLowUsage ? LowRing : NormalRing;
            vm.PercentBrush = vm.IsLowUsage ? LowText : NormalText;
            vm.RingVisibility = ratio > 0 ? Visibility.Visible : Visibility.Collapsed;

            // StrokeDashArray 的单位是描边宽度，不是像素
            double circumference = 2 * Math.PI * RingRadius;
            var dash = new DoubleCollection();
            dash.Add(circumference * ratio / RingStroke);
            dash.Add(circumference / RingStroke);
            vm.RingDash = dash;
            return vm;
        }

        private static Brush MakeRingBrush()
        {
            var brush = new LinearGradientBrush();
            brush.StartPoint = new Point(0, 0);
            brush.EndPoint = new Point(1, 1);
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x38, 0xBD, 0xF8), 0));
            brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x22, 0xD3, 0xEE), 1));
            brush.Freeze();
            return brush;
        }

        private static Brush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>文件夹树节点：懒加载子目录与占用体积</summary>
    public class FolderNode : INotifyPropertyChanged
    {
        private static readonly Brush SizeNormal = FrozenBrush("#7DE3F4");
        private static readonly Brush SizeLoading = FrozenBrush("#FBBF24");
        private static readonly Brush SizeDenied = FrozenBrush("#FB7185");
        private static readonly Brush SizeIdle = FrozenBrush("#64748B");

        private string _sizeText = "…";
        private Brush _sizeBrush = SizeIdle;
        private bool _isExpanded;
        private bool _isSelected;
        private bool _isLoading;

        public string Path { get; set; }
        public string Name { get; set; }
        public bool IsRoot { get; set; }
        public bool IsDummy { get; set; }
        public bool IsLoaded { get; set; }
        public ObservableCollection<FolderNode> Children { get; private set; }

        public FolderNode()
        {
            Children = new ObservableCollection<FolderNode>();
        }

        public static FolderNode Create(string path, string name, bool isRoot)
        {
            var node = new FolderNode();
            node.Path = path;
            node.Name = name;
            node.IsRoot = isRoot;
            node.Children.Add(CreateDummy());
            return node;
        }

        public static FolderNode CreateDummy()
        {
            var node = new FolderNode();
            node.IsDummy = true;
            node.Name = "加载中…";
            node._sizeText = "";
            return node;
        }

        public string SizeText
        {
            get { return _sizeText; }
            set
            {
                if (_sizeText == value) return;
                _sizeText = value;
                OnPropertyChanged("SizeText");
            }
        }

        public Brush SizeBrush
        {
            get { return _sizeBrush; }
            set
            {
                if (ReferenceEquals(_sizeBrush, value)) return;
                _sizeBrush = value;
                OnPropertyChanged("SizeBrush");
            }
        }

        public bool IsExpanded
        {
            get { return _isExpanded; }
            set
            {
                if (_isExpanded == value) return;
                _isExpanded = value;
                OnPropertyChanged("IsExpanded");
            }
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged("IsSelected");
            }
        }

        public bool IsLoading
        {
            get { return _isLoading; }
            set
            {
                if (_isLoading == value) return;
                _isLoading = value;
                OnPropertyChanged("IsLoading");
            }
        }

        public void SetSize(long bytes, bool denied)
        {
            SizeText = denied && bytes == 0 ? "无权限" : Format.Bytes(bytes);
            SizeBrush = denied ? SizeDenied : SizeNormal;
        }

        public void SetLoading()
        {
            SizeText = "计算中…";
            SizeBrush = SizeLoading;
        }

        public void SetIdle()
        {
            SizeText = "…";
            SizeBrush = SizeIdle;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private static Brush FrozenBrush(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>「仅清理 N 天前的文件」选项</summary>
    public class AgeOption : INotifyPropertyChanged
    {
        private bool _isSelected;

        public int Days { get; set; }
        public string Text { get; set; }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                OnPropertyChanged("IsSelected");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propertyName));
        }

        public static AgeOption[] CreateDefault()
        {
            return new AgeOption[]
            {
                Make(0, "不限"),
                Make(1, "1 天"),
                Make(3, "3 天"),
                Make(7, "7 天"),
                Make(30, "30 天")
            };
        }

        private static AgeOption Make(int days, string text)
        {
            var option = new AgeOption();
            option.Days = days;
            option.Text = text;
            return option;
        }
    }
}
