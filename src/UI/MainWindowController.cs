using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DiskCleaner.Core;
using DiskCleaner.Models;

namespace DiskCleaner.UI
{
    /// <summary>
    /// 主窗口的控制器。界面由 MainWindow.xaml 在运行时解析，
    /// 这里负责把控件找出来、接事件、跑扫描和清理的后台线程。
    /// </summary>
    public class MainWindowController
    {
        private readonly Window _win;
        private readonly Dispatcher _dispatcher;

        private readonly ObservableCollection<RuleVm> _rules = new ObservableCollection<RuleVm>();
        private readonly ObservableCollection<ScanRowVm> _rows = new ObservableCollection<ScanRowVm>();
        private readonly ObservableCollection<DriveVm> _drives = new ObservableCollection<DriveVm>();
        private readonly ObservableCollection<FolderNode> _treeRoots = new ObservableCollection<FolderNode>();

        private List<ScanItem> _items = new List<ScanItem>();
        private List<string> _driveRoots = new List<string>();
        private string _selectedDriveRoot;
        private HashSet<string> _scannedRuleIds = new HashSet<string>();
        private string _lastLogPath;
        private volatile bool _cancel;
        private volatile bool _treeCancel;
        private int _treeLoadingCount;
        private bool _busy;
        private string _counterVerb = "已发现";
        private DateTime _lastProgressAt;

        private ItemsControl _drivesItems;
        private ItemsControl _rulesItems;
        private ItemsControl _ageItems;
        private DataGrid _scanGrid;
        private DataGridColumn _pathColumn;
        private TextBlock _txtStatus;
        private TextBlock _txtTotal;
        private TextBlock _txtAdmin;
        private FrameworkElement _txtEmpty;
        private ProgressBar _progress;
        private Border _scanOverlay;
        private TextBlock _txtBusyTitle;
        private TextBlock _txtBusyCounter;
        private TextBlock _txtBusyPath;
        private TextBlock _txtBusyPercent;
        private DateTime _busyStartedAt;
        private ProgressBar _busyBar;
        private RotateTransform _spin;
        private System.Windows.Shapes.Ellipse _pulseDot;
        private Button _btnScan;
        private Button _btnClean;
        private Button _btnCancel;
        private Button _btnElevate;
        private Button _btnOpenLog;
        private Button _btnAddFolder;
        private Button _btnAll;
        private Button _btnNone;
        private Button _btnAllDrives;
        private RadioButton _tabScan;
        private RadioButton _tabTree;
        private Border _treePanel;
        private TreeView _folderTree;
        private TextBlock _txtTreePath;
        private TextBlock _txtTreeSize;
        private TextBlock _txtTreeHint;
        private Button _btnAddTreeFolder;
        private Button _btnTreeCancel;
        private Border _titleBar;
        private Button _btnMaximize;
        private AgeOption[] _ageOptions;

        public static Window CreateWindow()
        {
            var win = (Window)XamlReader.Parse(LoadXaml());
            using (Stream icon = Assembly.GetExecutingAssembly().GetManifestResourceStream("XYClear.ico"))
            {
                win.Icon = BitmapFrame.Create(icon, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            }
            var controller = new MainWindowController(win);
            win.Tag = controller;
            controller.Initialize();
            return win;
        }

        public static string LoadXaml()
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("MainWindow.xaml"))
            {
                if (stream == null) throw new InvalidOperationException("未找到内嵌的 MainWindow.xaml");
                using (var reader = new StreamReader(stream, Encoding.UTF8, true))
                {
                    return reader.ReadToEnd();
                }
            }
        }

        public MainWindowController(Window win)
        {
            _win = win;
            _dispatcher = win.Dispatcher;
            Bind();
        }

        private T Find<T>(string name) where T : class
        {
            object control = _win.FindName(name);
            if (control == null) throw new InvalidOperationException("界面缺少控件：" + name);
            return control as T;
        }

        private void Bind()
        {
            _drivesItems = Find<ItemsControl>("DrivesItems");
            _rulesItems = Find<ItemsControl>("RulesItems");
            _ageItems = Find<ItemsControl>("AgeItems");
            _scanGrid = Find<DataGrid>("ScanGrid");
            _txtStatus = Find<TextBlock>("TxtStatus");
            _txtTotal = Find<TextBlock>("TxtTotal");
            _txtAdmin = Find<TextBlock>("TxtAdmin");
            _txtEmpty = Find<FrameworkElement>("TxtEmpty");
            _progress = Find<ProgressBar>("Progress");
            _scanOverlay = Find<Border>("ScanOverlay");
            _txtBusyTitle = Find<TextBlock>("TxtBusyTitle");
            _txtBusyCounter = Find<TextBlock>("TxtBusyCounter");
            _txtBusyPath = Find<TextBlock>("TxtBusyPath");
            _txtBusyPercent = Find<TextBlock>("TxtBusyPercent");
            _busyBar = Find<ProgressBar>("BusyBar");
            _spin = Find<RotateTransform>("SpinRotate");
            _pulseDot = Find<System.Windows.Shapes.Ellipse>("PulseDot");
            _btnScan = Find<Button>("BtnScan");
            _btnClean = Find<Button>("BtnClean");
            _btnCancel = Find<Button>("BtnCancel");
            _btnElevate = Find<Button>("BtnElevate");
            _btnOpenLog = Find<Button>("BtnOpenLog");
            _btnAddFolder = Find<Button>("BtnAddFolder");
            _btnAll = Find<Button>("BtnAll");
            _btnNone = Find<Button>("BtnNone");
            _btnAllDrives = Find<Button>("BtnAllDrives");
            _tabScan = Find<RadioButton>("TabScan");
            _tabTree = Find<RadioButton>("TabTree");
            _treePanel = Find<Border>("TreePanel");
            _folderTree = Find<TreeView>("FolderTree");
            _txtTreePath = Find<TextBlock>("TxtTreePath");
            _txtTreeSize = Find<TextBlock>("TxtTreeSize");
            _txtTreeHint = Find<TextBlock>("TxtTreeHint");
            _btnAddTreeFolder = Find<Button>("BtnAddTreeFolder");
            _btnTreeCancel = Find<Button>("BtnTreeCancel");
            _titleBar = Find<Border>("TitleBar");
            _btnMaximize = Find<Button>("BtnMaximize");

            Find<Button>("BtnMinimize").Click += delegate(object sender, RoutedEventArgs e)
            {
                _win.WindowState = WindowState.Minimized;
            };
            _btnMaximize.Click += delegate(object sender, RoutedEventArgs e) { ToggleMaximize(); };
            Find<Button>("BtnClose").Click += delegate(object sender, RoutedEventArgs e) { _win.Close(); };
            _titleBar.MouseLeftButtonDown += OnTitleBarMouseDown;
            _win.StateChanged += delegate(object sender, EventArgs e)
            {
                _btnMaximize.Content = _win.WindowState == WindowState.Maximized ? "❐" : "□";
            };

            _btnScan.Click += OnScanClick;
            _btnClean.Click += OnCleanClick;
            _btnCancel.Click += OnCancelClick;
            _btnElevate.Click += OnElevateClick;
            _btnOpenLog.Click += OnOpenLogClick;
            _btnAddFolder.Click += OnAddFolderClick;
            _btnAll.Click += delegate(object sender, RoutedEventArgs e) { SetAllChecked(true); };
            _btnNone.Click += delegate(object sender, RoutedEventArgs e) { SetAllChecked(false); };

            // 路径列自己算宽度：星号列在这个表格里会被压成几像素
            if (_scanGrid.Columns.Count > 2) _pathColumn = _scanGrid.Columns[2];
            _scanGrid.SizeChanged += delegate(object sender, SizeChangedEventArgs e) { FitPathColumn(); };

            // 「移除」按钮在数据模板里，事件靠冒泡统一接
            _rulesItems.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnRulesButtonClick));
            _drivesItems.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnDriveCardClick));

            _btnAllDrives.Click += delegate(object sender, RoutedEventArgs e) { SelectDrive(null); };
            _tabScan.Checked += delegate(object sender, RoutedEventArgs e) { ShowScanView(); };
            _tabTree.Checked += delegate(object sender, RoutedEventArgs e) { ShowTreeView(); };
            _folderTree.AddHandler(TreeViewItem.ExpandedEvent, new RoutedEventHandler(OnTreeExpanded));
            _folderTree.SelectedItemChanged += OnTreeSelectionChanged;
            _btnAddTreeFolder.Click += OnAddTreeFolderClick;
            _btnTreeCancel.Click += delegate(object sender, RoutedEventArgs e)
            {
                _treeCancel = true;
                _txtTreeHint.Text = "正在停止计算…";
            };
        }

        private void OnTitleBarMouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton != System.Windows.Input.MouseButton.Left) return;
            if (e.ClickCount == 2)
            {
                ToggleMaximize();
                return;
            }
            if (_win.WindowState == WindowState.Maximized) return;
            _win.DragMove();
        }

        private void ToggleMaximize()
        {
            _win.WindowState = _win.WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
        }

        public void Initialize()
        {
            _drivesItems.ItemsSource = _drives;
            _rulesItems.ItemsSource = _rules;
            _scanGrid.ItemsSource = _rows;
            _folderTree.ItemsSource = _treeRoots;

            _ageOptions = AgeOption.CreateDefault();
            _ageItems.ItemsSource = _ageOptions;
            _ageOptions[3].IsSelected = true;

            foreach (CleanRule rule in RuleRegistry.CreateDefault())
            {
                AddRuleVm(new RuleVm(rule));
            }

            RefreshDrives();
            RebuildTreeRoots();
            _tabTree.IsChecked = true;
            ShowTreeView();

            bool admin = IsAdmin();
            _txtAdmin.Text = admin ? "管理员" : "普通权限";
            _btnElevate.Visibility = admin ? Visibility.Collapsed : Visibility.Visible;

            _scanGrid.Visibility = Visibility.Collapsed;
            SetStatus("就绪。先扫描，再清理。");
        }

        private void AddRuleVm(RuleVm vm)
        {
            vm.PropertyChanged += delegate(object sender, PropertyChangedEventArgs e)
            {
                if (e.PropertyName == "IsChecked") UpdateTotal();
            };
            _rules.Add(vm);
        }

        private void RefreshDrives()
        {
            _driveRoots = DriveScanner.GetFixedDriveRoots();
            _drives.Clear();
            foreach (DriveUsage usage in DriveScanner.GetFixedDrives())
            {
                DriveVm vm = DriveVm.From(usage);
                vm.IsSelected = _selectedDriveRoot != null &&
                    string.Equals(vm.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase);
                _drives.Add(vm);
            }
            if (_selectedDriveRoot != null && !_driveRoots.Contains(_selectedDriveRoot))
            {
                _selectedDriveRoot = null;
            }
        }

        private static bool IsAdmin()
        {
            try
            {
                var principal = new WindowsPrincipal(WindowsIdentity.GetCurrent());
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch (Exception)
            {
                return false;
            }
        }

        // ------------------------------------------------------------ 磁盘选择 / 文件夹树

        private void OnDriveCardClick(object sender, RoutedEventArgs e)
        {
            var source = e.OriginalSource as FrameworkElement;
            if (source == null) return;
            var vm = source.DataContext as DriveVm;
            if (vm == null) return;
            SelectDrive(vm.Root);
        }

        private void SelectDrive(string root)
        {
            _selectedDriveRoot = root;
            foreach (DriveVm vm in _drives)
            {
                vm.IsSelected = root != null && string.Equals(vm.Root, root, StringComparison.OrdinalIgnoreCase);
            }
            RebuildTreeRoots();
            _tabTree.IsChecked = true;
            ShowTreeView();

            if (root == null)
            {
                SetStatus("已选择全部磁盘。展开文件夹可查看占用，扫描将覆盖所有固定盘。");
                return;
            }

            SetStatus("已选择 " + root + "，正在读取文件夹…");
            foreach (FolderNode node in _treeRoots)
            {
                if (!string.Equals(node.Path, root, StringComparison.OrdinalIgnoreCase)) continue;
                node.IsExpanded = true;
                LoadNode(node);
                break;
            }
        }

        private List<string> ScanRoots()
        {
            if (_selectedDriveRoot != null) return new List<string> { _selectedDriveRoot };
            return new List<string>(_driveRoots);
        }

        private void RebuildTreeRoots()
        {
            _treeCancel = true;
            _treeRoots.Clear();
            foreach (DriveUsage usage in DriveScanner.GetFixedDrives())
            {
                if (_selectedDriveRoot != null &&
                    !string.Equals(usage.Root, _selectedDriveRoot, StringComparison.OrdinalIgnoreCase)) continue;
                FolderNode node = FolderNode.Create(usage.Root, usage.Name, true);
                node.SetSize(usage.UsedBytes, false);
                _treeRoots.Add(node);
            }
            _txtTreePath.Text = "未选择文件夹";
            _txtTreeSize.Text = "";
            _btnAddTreeFolder.IsEnabled = false;
        }

        private void ShowScanView()
        {
            _treePanel.Visibility = Visibility.Collapsed;
            bool hasRows = _rows.Count > 0;
            _scanGrid.Visibility = hasRows ? Visibility.Visible : Visibility.Collapsed;
            _txtEmpty.Visibility = hasRows ? Visibility.Collapsed : Visibility.Visible;
            _scanOverlay.Visibility = _busy ? Visibility.Visible : Visibility.Collapsed;
        }

        private void ShowTreeView()
        {
            _treePanel.Visibility = Visibility.Visible;
            _scanGrid.Visibility = Visibility.Collapsed;
            _txtEmpty.Visibility = Visibility.Collapsed;
            _scanOverlay.Visibility = Visibility.Collapsed;
        }

        private void OnTreeExpanded(object sender, RoutedEventArgs e)
        {
            var item = e.OriginalSource as TreeViewItem;
            if (item == null) return;
            var node = item.DataContext as FolderNode;
            if (node == null || node.IsDummy) return;
            LoadNode(node);
        }

        private void LoadNode(FolderNode node)
        {
            if (node.IsLoaded || node.IsLoading) return;
            node.IsLoading = true;
            node.SetLoading();
            _treeCancel = false;
            _treeLoadingCount++;
            _btnTreeCancel.IsEnabled = true;
            _txtTreeHint.Text = "正在计算占用…";

            string path = node.Path;
            bool isRoot = node.IsRoot;
            var thread = new Thread(delegate()
            {
                FolderMeasure result = FolderExplorer.Measure(path,
                    delegate { return _treeCancel; },
                    delegate(string current)
                    {
                        _dispatcher.BeginInvoke(new Action(delegate
                        {
                            _txtTreeHint.Text = "正在计算：" + current;
                        }));
                    });
                bool cancelled = _treeCancel;
                _dispatcher.BeginInvoke(new Action(delegate
                {
                    _treeLoadingCount--;
                    if (_treeLoadingCount <= 0)
                    {
                        _treeLoadingCount = 0;
                        _btnTreeCancel.IsEnabled = false;
                    }
                    node.IsLoading = false;

                    if (cancelled)
                    {
                        node.IsLoaded = false;
                        node.Children.Clear();
                        node.Children.Add(FolderNode.CreateDummy());
                        node.IsExpanded = false;
                        node.SetIdle();
                        _txtTreeHint.Text = "已停止计算。可重新展开文件夹。";
                        return;
                    }

                    node.Children.Clear();
                    var keys = new List<string>(result.ChildBytes.Keys);
                    keys.Sort(StringComparer.OrdinalIgnoreCase);
                    foreach (string child in keys)
                    {
                        FolderNode childNode = FolderNode.Create(child, Path.GetFileName(child), false);
                        long bytes;
                        result.ChildBytes.TryGetValue(child, out bytes);
                        bool denied;
                        result.ChildDenied.TryGetValue(child, out denied);
                        childNode.SetSize(bytes, denied);
                        node.Children.Add(childNode);
                    }
                    node.IsLoaded = true;
                    if (!isRoot) node.SetSize(result.Bytes, result.AccessDenied);
                    _txtTreeHint.Text = result.AccessDenied
                        ? "部分目录无权限，体积可能不完整。"
                        : "展开文件夹继续浏览；选中后可加入清理项。";
                    UpdateTreeSelection(node);
                }));
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void OnTreeSelectionChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            UpdateTreeSelection(e.NewValue as FolderNode);
        }

        private void UpdateTreeSelection(FolderNode node)
        {
            if (node == null || node.IsDummy)
            {
                _txtTreePath.Text = "未选择文件夹";
                _txtTreeSize.Text = "";
                _btnAddTreeFolder.IsEnabled = false;
                return;
            }
            _txtTreePath.Text = node.Path;
            _txtTreeSize.Text = node.SizeText;
            _btnAddTreeFolder.IsEnabled = !_busy && !node.IsRoot && !PathGuard.IsProtectedRoot(node.Path);
        }

        private void OnAddTreeFolderClick(object sender, RoutedEventArgs e)
        {
            var node = _folderTree.SelectedItem as FolderNode;
            if (node == null || node.IsDummy) return;
            TryAddCustomFolder(node.Path);
        }

        // ------------------------------------------------------------ 扫描

        private void OnScanClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            StartScan();
        }

        private void StartScan()
        {
            List<CleanRule> selected = CheckedRules();
            if (selected.Count == 0)
            {
                SetStatus("请至少勾选一个清理项");
                return;
            }

            int minAge = CurrentMinAge();
            List<string> roots = ScanRoots();
            _scannedRuleIds = new HashSet<string>();
            foreach (CleanRule rule in selected) _scannedRuleIds.Add(rule.Id);

            _cancel = false;
            _tabScan.IsChecked = true;
            ShowScanView();
            SetBusy(true, "正在扫描…", "已发现");
            SetStatus(_selectedDriveRoot == null ? "正在扫描全部磁盘…" : "正在扫描 " + _selectedDriveRoot + "…");

            RunAsync(
                delegate
                {
                    var scanner = new Scanner();
                    return scanner.Scan(selected, minAge, roots, ReportProgress, IsCancelled);
                },
                delegate(object result) { EndScan((List<ScanItem>)result); },
                "扫描");
        }

        private void EndScan(List<ScanItem> items)
        {
            _items = items;
            RebuildRows();

            var sizes = new Dictionary<string, long>();
            foreach (ScanItem item in items)
            {
                long current;
                sizes.TryGetValue(item.Rule.Id, out current);
                sizes[item.Rule.Id] = current + item.Bytes;
            }
            foreach (RuleVm vm in _rules)
            {
                long bytes;
                sizes.TryGetValue(vm.Rule.Id, out bytes);
                vm.SizeText = _scannedRuleIds.Contains(vm.Rule.Id) ? Format.Bytes(bytes) : "未扫描";
            }

            SetBusy(false);
            UpdateTotal();
            SetStatus(string.Format("扫描完成：{0} 个目录。{1}", items.Count, TotalText()));
        }

        private void RebuildRows()
        {
            _rows.Clear();
            foreach (ScanItem item in _items)
            {
                _rows.Add(ScanRowVm.From(item));
            }
            bool hasRows = _rows.Count > 0;
            if (_tabScan.IsChecked == true)
            {
                _scanGrid.Visibility = hasRows ? Visibility.Visible : Visibility.Collapsed;
                _txtEmpty.Visibility = hasRows ? Visibility.Collapsed : Visibility.Visible;
            }
            FitPathColumn();
        }

        /// <summary>路径列吃掉表格剩余宽度，其余列保持固定</summary>
        private void FitPathColumn()
        {
            if (_pathColumn == null || _scanGrid.ActualWidth <= 0) return;

            double others = 0;
            foreach (DataGridColumn column in _scanGrid.Columns)
            {
                if (!ReferenceEquals(column, _pathColumn)) others += column.ActualWidth;
            }

            double width = _scanGrid.ActualWidth - others - 2;
            if (width < 100) width = 100;
            if (Math.Abs(_pathColumn.ActualWidth - width) > 1) _pathColumn.Width = width;
        }

        // ------------------------------------------------------------ 清理

        private void OnCleanClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;

            HashSet<string> checkedIds = CheckedRuleIds();
            var targets = new List<ScanItem>();
            long totalBytes = 0;
            int totalFiles = 0;
            foreach (ScanItem item in _items)
            {
                if (!checkedIds.Contains(item.Rule.Id)) continue;
                if (item.Files <= 0) continue;
                targets.Add(item);
                totalBytes += item.Bytes;
                totalFiles += item.Files;
            }

            if (targets.Count == 0)
            {
                SetStatus("没有可清理的内容，请先扫描");
                return;
            }

            if (!ConfirmClean(targets, totalBytes, totalFiles)) return;

            int minAge = CurrentMinAge();
            _cancel = false;
            _tabScan.IsChecked = true;
            ShowScanView();
            SetBusy(true, "正在清理…", "已删除");
            SetStatus("正在清理…");

            RunAsync(
                delegate
                {
                    using (var logger = new CleanLogger())
                    {
                        _lastLogPath = logger.FilePath;
                        var cleaner = new Cleaner();
                        return cleaner.Clean(targets, minAge, logger, ReportProgress, IsCancelled);
                    }
                },
                delegate(object result) { EndClean((CleanReport)result); },
                "清理");
        }

        private bool ConfirmClean(List<ScanItem> targets, long totalBytes, int totalFiles)
        {
            var sb = new StringBuilder();
            var seen = new HashSet<string>();
            bool hasDangerous = false;
            bool needsAdmin = false;

            foreach (ScanItem item in targets)
            {
                string key = item.Rule.Id;
                if (seen.Contains(key)) continue;
                seen.Add(key);
                if (item.Rule.Dangerous) hasDangerous = true;
                if (item.Rule.NeedsAdmin) needsAdmin = true;

                long bytes = 0;
                int files = 0;
                foreach (ScanItem other in targets)
                {
                    if (other.Rule.Id != key) continue;
                    bytes += other.Bytes;
                    files += other.Files;
                }
                sb.AppendLine(string.Format("[{0}] {1}    {2} 个文件，{3}",
                    item.Rule.Category, item.Rule.Name, files, Format.Bytes(bytes)));
            }

            sb.AppendLine();
            sb.AppendLine(string.Format("合计：{0} 个文件，约 {1}", totalFiles, Format.Bytes(totalBytes)));
            sb.AppendLine(string.Format("仅删除 {0} 之前的文件", CurrentMinAge() == 0 ? "任意时间" : CurrentMinAge() + " 天"));

            var message = new StringBuilder();
            message.Append("将永久删除下面这些内容，删除后无法恢复。");
            if (hasDangerous) message.Append("\n其中包含「回收站」：清空后里面被你删掉的文件将无法找回。");
            if (needsAdmin && !IsAdmin()) message.Append("\n部分项目需要管理员权限，当前权限下会被跳过；可先点右上角「以管理员身份运行」。");

            return MessageDialog.Confirm(_win, "确认清理", message.ToString(), sb.ToString(), true);
        }

        private void EndClean(CleanReport report)
        {
            RefreshDrives();
            RebuildTreeRoots();
            SetBusy(false);

            var sb = new StringBuilder();
            sb.AppendLine(string.Format("删除文件：{0} 个", report.DeletedFiles));
            sb.AppendLine(string.Format("释放空间：{0}", Format.Bytes(report.FreedBytes)));
            sb.AppendLine(string.Format("占用中跳过：{0} 个", report.SkippedLocked));
            sb.AppendLine(string.Format("无权限/失败：{0} 个", report.Failed));
            sb.AppendLine(string.Format("清理空目录：{0} 个", report.RemovedDirs));
            if (report.Cancelled) sb.AppendLine("（已手动取消）");
            if (!string.IsNullOrEmpty(_lastLogPath)) sb.AppendLine("日志：" + _lastLogPath);
            if (report.Failures.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("失败样例：");
                int shown = 0;
                foreach (string failure in report.Failures)
                {
                    sb.AppendLine("  " + failure);
                    if (++shown >= 8) break;
                }
            }

            MessageDialog.Info(_win, "清理完成",
                report.Cancelled ? "清理已取消，已删除的部分无法恢复。" : "清理完成。", sb.ToString());

            _items = new List<ScanItem>();
            RebuildRows();
            foreach (RuleVm vm in _rules) vm.SizeText = "未扫描";
            UpdateTotal();
            SetStatus(string.Format("清理完成，释放 {0}。重新扫描可查看最新状态。", Format.Bytes(report.FreedBytes)));
        }

        // ------------------------------------------------------------ 辅助

        private List<CleanRule> CheckedRules()
        {
            var list = new List<CleanRule>();
            foreach (RuleVm vm in _rules)
            {
                if (vm.IsChecked) list.Add(vm.Rule);
            }
            return list;
        }

        private HashSet<string> CheckedRuleIds()
        {
            var ids = new HashSet<string>();
            foreach (RuleVm vm in _rules)
            {
                if (vm.IsChecked) ids.Add(vm.Rule.Id);
            }
            return ids;
        }

        private void SetAllChecked(bool value)
        {
            if (_busy) return;
            foreach (RuleVm vm in _rules) vm.IsChecked = value;
            UpdateTotal();
        }

        private int CurrentMinAge()
        {
            if (_ageOptions != null)
            {
                foreach (AgeOption option in _ageOptions)
                {
                    if (option.IsSelected) return option.Days;
                }
            }
            return 7;
        }

        private string TotalText()
        {
            HashSet<string> checkedIds = CheckedRuleIds();
            long bytes = 0;
            int files = 0;
            foreach (ScanItem item in _items)
            {
                if (!checkedIds.Contains(item.Rule.Id)) continue;
                bytes += item.Bytes;
                files += item.Files;
            }
            if (_items.Count == 0) return "";
            return string.Format("已勾选 {0} 个文件，{1}", files, Format.Bytes(bytes));
        }

        private void UpdateTotal()
        {
            _txtTotal.Text = TotalText();
            if (_busy) return;

            bool any = false;
            HashSet<string> checkedIds = CheckedRuleIds();
            foreach (ScanItem item in _items)
            {
                if (checkedIds.Contains(item.Rule.Id) && item.Files > 0)
                {
                    any = true;
                    break;
                }
            }
            _btnClean.IsEnabled = any;
        }

        private void SetBusy(bool busy, string title = null, string verb = null)
        {
            _busy = busy;
            _btnScan.IsEnabled = !busy;
            _btnCancel.IsEnabled = busy;
            _btnAddFolder.IsEnabled = !busy;
            _btnAll.IsEnabled = !busy;
            _btnNone.IsEnabled = !busy;
            _btnElevate.IsEnabled = !busy;
            _btnAddTreeFolder.IsEnabled = !busy;
            _progress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
            _scanOverlay.Visibility = busy && _tabScan.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;

            if (busy)
            {
                if (title != null) _txtBusyTitle.Text = title;
                if (verb != null) _counterVerb = verb;
                _txtBusyCounter.Text = _counterVerb + " 0 个文件 · 0 B";
                _txtBusyPath.Text = "";
                _txtBusyPercent.Text = "0%";
                _busyStartedAt = DateTime.Now;
                _busyBar.Value = 0;
                _progress.Value = 0;
                StartAnimations();
                _btnClean.IsEnabled = false;
            }
            else
            {
                StopAnimations();
                UpdateTotal();
            }
        }

        private void StartAnimations()
        {
            var spin = new DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(1.3)));
            spin.RepeatBehavior = RepeatBehavior.Forever;
            _spin.BeginAnimation(RotateTransform.AngleProperty, spin);

            var pulse = new DoubleAnimation(0.25, 1.0, new Duration(TimeSpan.FromSeconds(0.9)));
            pulse.AutoReverse = true;
            pulse.RepeatBehavior = RepeatBehavior.Forever;
            _pulseDot.BeginAnimation(UIElement.OpacityProperty, pulse);
        }

        private void StopAnimations()
        {
            _spin.BeginAnimation(RotateTransform.AngleProperty, null);
            _pulseDot.BeginAnimation(UIElement.OpacityProperty, null);
            _pulseDot.Opacity = 0.4;
        }

        private void SetStatus(string text)
        {
            _txtStatus.Text = text;
        }

        private bool IsCancelled()
        {
            return _cancel;
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            _cancel = true;
            SetStatus("正在取消…");
        }

        /// <summary>后台线程跑活，结果回到界面线程</summary>
        private void RunAsync(Func<object> work, Action<object> done, string what)
        {
            var thread = new Thread(delegate()
            {
                object result = null;
                Exception error = null;
                try
                {
                    result = work();
                }
                catch (Exception ex)
                {
                    error = ex;
                }

                _dispatcher.BeginInvoke(new Action(delegate
                {
                    if (error != null)
                    {
                        SetBusy(false);
                        SetStatus(what + "失败：" + error.Message);
                        MessageDialog.Info(_win, what + "失败", error.Message, null);
                    }
                    else
                    {
                        done(result);
                    }
                }));
            });
            thread.IsBackground = true;
            thread.Start();
        }

        private void ReportProgress(ScanProgress progress)
        {
            if (progress == null) return;
            DateTime now = DateTime.Now;
            if ((now - _lastProgressAt).TotalMilliseconds < 120) return;
            _lastProgressAt = now;

            string path = progress.Path ?? "";
            string text = path.Length > 78 ? "…" + path.Substring(path.Length - 76) : path;
            string counter = BuildCounter(progress);
            string percentText = BuildPercentText(progress);
            double percent = progress.Percent;

            _dispatcher.BeginInvoke(new Action(delegate
            {
                _txtBusyPath.Text = text;
                _txtBusyCounter.Text = counter;
                _txtBusyPercent.Text = percentText;
                _busyBar.Value = percent;
                _progress.Value = percent;
                _txtStatus.Text = "正在处理：" + text;
            }));
        }

        private string BuildCounter(ScanProgress progress)
        {
            if (progress.PlannedBytes > 0)
            {
                return string.Format("{0} {1} 个文件 · {2} / {3}", _counterVerb, progress.Files,
                    Format.Bytes(progress.Bytes), Format.Bytes(progress.PlannedBytes));
            }
            return string.Format("{0} {1} 个文件 · {2}", _counterVerb, progress.Files,
                Format.Bytes(progress.Bytes));
        }

        private string BuildPercentText(ScanProgress progress)
        {
            string text = string.Format("{0:0}%", progress.Percent);
            string eta = EstimateRemaining(progress);
            if (eta != null) text += " · 剩余约 " + eta;
            return text;
        }

        /// <summary>按已完成的量估算剩余时间，量太少时不显示，避免数字乱跳</summary>
        private string EstimateRemaining(ScanProgress progress)
        {
            double elapsed = (DateTime.Now - _busyStartedAt).TotalSeconds;
            if (elapsed < 1) return null;

            if (progress.PlannedBytes > 0)
            {
                long remaining = progress.PlannedBytes - progress.Bytes;
                if (remaining <= 0 || progress.Bytes <= 0) return null;
                return Format.Duration(remaining / (progress.Bytes / elapsed));
            }

            if (progress.Total > 0 && progress.Done > 0 && progress.Done < progress.Total)
            {
                return Format.Duration(elapsed / progress.Done * (progress.Total - progress.Done));
            }
            return null;
        }

        // ------------------------------------------------------------ 自定义文件夹 / 提权 / 日志

        private void OnAddFolderClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;

            var dialog = new System.Windows.Forms.FolderBrowserDialog();
            dialog.Description = "选择要清理的文件夹（只删除该文件夹内的文件，文件夹本身保留）";
            dialog.ShowNewFolderButton = false;
            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            TryAddCustomFolder(dialog.SelectedPath);
        }

        private void TryAddCustomFolder(string rawPath)
        {
            string path = PathGuard.Normalize(rawPath);
            if (path == null)
            {
                SetStatus("路径无效：" + rawPath);
                return;
            }
            if (PathGuard.IsProtectedRoot(path))
            {
                MessageDialog.Info(_win, "不能清理这个位置",
                    "系统目录、盘根目录和用户文档目录不允许整体清理，请选择更具体的子文件夹。", path);
                return;
            }
            foreach (RuleVm vm in _rules)
            {
                if (!vm.Rule.IsCustom) continue;
                if (string.Equals(PathGuard.Normalize(vm.Rule.Paths[0]), path, StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus("已经添加过这个文件夹：" + path);
                    return;
                }
            }

            var rule = new CleanRule();
            rule.Id = "custom-" + Guid.NewGuid().ToString("N");
            rule.Name = "自定义：" + Path.GetFileName(path);
            rule.Category = "自定义";
            rule.Description = path;
            rule.IsCustom = true;
            rule.Paths.Add(path);
            AddRuleVm(new RuleVm(rule));
            SetStatus("已添加自定义文件夹：" + path);
        }

        private void OnRulesButtonClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            var source = e.OriginalSource as FrameworkElement;
            if (source == null) return;
            var vm = source.DataContext as RuleVm;
            if (vm == null || !vm.Rule.IsCustom) return;

            _rules.Remove(vm);
            _items.RemoveAll(delegate(ScanItem item) { return item.Rule.Id == vm.Rule.Id; });
            RebuildRows();
            UpdateTotal();
            SetStatus("已移除自定义文件夹：" + vm.Rule.Paths[0]);
        }

        private void OnElevateClick(object sender, RoutedEventArgs e)
        {
            try
            {
                var psi = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                _win.Close();
            }
            catch (Exception ex)
            {
                MessageDialog.Info(_win, "无法提权", ex.Message, null);
            }
        }

        private void OnOpenLogClick(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!string.IsNullOrEmpty(_lastLogPath) && File.Exists(_lastLogPath))
                {
                    Process.Start("explorer.exe", "/select,\"" + _lastLogPath + "\"");
                    return;
                }
                Directory.CreateDirectory(CleanLogger.LogDirectory);
                Process.Start(CleanLogger.LogDirectory);
            }
            catch (Exception ex)
            {
                SetStatus("打开日志失败：" + ex.Message);
            }
        }

        // ------------------------------------------------------------ 自检用

        /// <summary>自检用：把界面切到「扫描中」并填上假进度，方便渲染截图</summary>
        public void ShowFakeBusy()
        {
            _tabScan.IsChecked = true;
            ShowScanView();
            SetBusy(true, "正在扫描…", "已发现");
            _txtBusyCounter.Text = "已发现 128,430 个文件 · 3.21 GB";
            _txtBusyPercent.Text = "42% · 剩余约 1 分 12 秒";
            _txtBusyPath.Text = @"C:\Users\admin\AppData\Local\Temp\";
            _busyBar.Value = 42;
            _progress.Value = 42;
            _txtStatus.Text = "正在处理：…\\AppData\\Local\\Temp";
        }

        /// <summary>自检用：不依赖屏幕，直接把界面渲染成 PNG</summary>
        public void RenderTo(string filePath)
        {
            var panel = _win.Content as Panel;
            if (panel == null) throw new InvalidOperationException("窗口内容不是面板");

            double width = _win.Width;
            double height = _win.Height;
            panel.Measure(new Size(width, height));
            panel.Arrange(new Rect(0, 0, width, height));
            panel.UpdateLayout();
            FitPathColumn();
            panel.UpdateLayout();

            Brush original = panel.Background;
            panel.Background = _win.Background;
            try
            {
                var bitmap = new RenderTargetBitmap((int)width, (int)height, 96, 96, PixelFormats.Pbgra32);
                bitmap.Render(panel);

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (FileStream stream = File.Create(filePath))
                {
                    encoder.Save(stream);
                }
            }
            finally
            {
                panel.Background = original;
            }
        }

        /// <summary>自检用：展示文件夹树样例，不读取真实磁盘</summary>
        public void ShowTreePreview()
        {
            _tabTree.IsChecked = true;
            ShowTreeView();
            if (_treeRoots.Count == 0) return;
            FolderNode root = _treeRoots[0];
            root.Children.Clear();
            string[] names = { "Users", "Windows", "Program Files", "Temp", "Projects" };
            long[] sizes = { 48318382080, 21474836480, 16106127360, 3221225472, 8589934592 };
            for (int i = 0; i < names.Length; i++)
            {
                FolderNode child = FolderNode.Create(Path.Combine(root.Path, names[i]), names[i], false);
                child.SetSize(sizes[i], i == 1);
                root.Children.Add(child);
            }
            root.IsLoaded = true;
            root.IsExpanded = true;
            if (root.Children.Count > 3)
            {
                FolderNode selected = root.Children[3];
                selected.IsSelected = true;
                UpdateTreeSelection(selected);
            }
            _txtTreeHint.Text = "展开文件夹继续浏览；选中后可加入清理项。";
        }

        /// <summary>不弹窗、只验证界面能解析、绑定和布局</summary>
        public string SmokeTest()
        {
            var sb = new StringBuilder();
            sb.AppendLine("窗口标题：" + _win.Title);
            sb.AppendLine("规则数：" + _rules.Count);
            sb.AppendLine("磁盘数：" + _drives.Count);
            sb.AppendLine("文件夹树根节点：" + _treeRoots.Count);

            AddSampleRow(0, @"C:\Users\admin\AppData\Local\Temp", 301184512, 45231, "可清理");
            AddSampleRow(3, @"C:\Users\admin\AppData\Local\Google\Chrome\User Data\Default\Cache", 1845493760, 48219, "可清理");
            AddSampleRow(10, @"C:\Users\admin\AppData\Local\npm-cache", 411041792, 17092, "可清理");
            AddSampleRow(2, @"C:\Windows\Temp", 13631488, 459, "部分可清理·无权限");
            AddSampleRow(6, @"C:\Windows\Logs\WindowsUpdate", 2736783, 9, "可清理");
            AddSampleRow(8, @"C:\Windows\Minidump", 0, 0, "无权限（需管理员）");
            _tabScan.IsChecked = true;
            ShowScanView();

            // 动画在后台线程之外单独跑一遍，确认不会抛
            SetBusy(true, "正在扫描…", "已发现");
            ReportProgress(new ScanProgress { Path = @"C:\示例\Temp", Label = "示例", Done = 1, Total = 4, Files = 42, Bytes = 123456789 });
            SetBusy(false);
            _scanGrid.Visibility = Visibility.Visible;
            _txtEmpty.Visibility = Visibility.Collapsed;

            var root = _win.Content as FrameworkElement;
            if (root == null) throw new InvalidOperationException("窗口内容不是可视元素");
            root.Measure(new Size(1100, 740));
            root.Arrange(new Rect(0, 0, 1100, 740));
            root.UpdateLayout();

            sb.AppendLine("布局尺寸：" + root.DesiredSize.Width + " x " + root.DesiredSize.Height);
            sb.AppendLine("明细行数：" + _rows.Count);
            return sb.ToString();
        }

        /// <summary>自检用：真实跑一次扫描并泵消息循环，返回结束状态</summary>
        public string DebugRunScan(int timeoutMs)
        {
            StartScan();
            DateTime start = DateTime.Now;
            while (_busy && (DateTime.Now - start).TotalMilliseconds < timeoutMs)
            {
                var frame = new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,
                    new Action(delegate { frame.Continue = false; }));
                Dispatcher.PushFrame(frame);
                Thread.Sleep(10);
            }
            return string.Format("checked={0} busy={1} scanEnabled={2} rows={3} status={4}",
                CheckedRules().Count, _busy, _btnScan.IsEnabled, _rows.Count, _txtStatus.Text);
        }

        private void AddSampleRow(int ruleIndex, string path, long bytes, int files, string status)
        {
            var item = new ScanItem();
            item.Rule = _rules[ruleIndex].Rule;
            item.Path = path;
            item.Bytes = bytes;
            item.Files = files;
            item.Status = status;
            _rows.Add(ScanRowVm.From(item));
        }
    }
}
