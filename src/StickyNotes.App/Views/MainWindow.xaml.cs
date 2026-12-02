using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using StickyNotes.App.Controls;
using StickyNotes.App.Screenshot;
using StickyNotes.App.Services;
using StickyNotes.App.ViewModels;
using StickyNotes.Platform.Windowing;
using Wpf.Ui.Controls;

namespace StickyNotes.App.Views;

public partial class MainWindow : FluentWindow
{
    private const string NoteDragFormat = "StickyNotes.NoteId";
    private const int ScreenshotHotkeyId = 0x5A01;
    private const int WmHotkey = 0x0312;

    private readonly MainViewModel _viewModel;
    private Point _dragOrigin;
    private NoteViewModel? _dragSource;
    private const double CollapseWidth = 24;

    private bool _allowClose;
    private bool _layoutReady;
    private HwndSource? _source;

    public MainWindow(MainViewModel viewModel)
    {
        _viewModel = viewModel;

        InitializeComponent();

        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;

        PrimaryEditor.CaretPositionChanged += OnCaretPositionChanged;
        SecondaryEditor.CaretPositionChanged += OnCaretPositionChanged;

        PrimaryEditor.ScreenshotRequested += OnScreenshotRequested;
        SecondaryEditor.ScreenshotRequested += OnScreenshotRequested;

        SourceInitialized += OnSourceInitialized;
        Loaded += OnLoaded;
        Closing += OnClosing;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        var handle = new WindowInteropHelper(this).Handle;
        WindowEffects.SetRoundedCorners(handle);

        _source = HwndSource.FromHwnd(handle);
        _source?.AddHook(WndProc);

        RegisterScreenshotHotkey();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.InitializeAsync();

        // 「打开方式」/ 命令行传入的文件
        foreach (var file in App.StartupFiles)
        {
            await _viewModel.OpenPathAsync(file);
        }

        SyncSidebar();
        SyncPreview();
        SyncSplit();

        _layoutReady = true;
    }

    private void OnCaretPositionChanged(object? sender, CaretPositionEventArgs e)
        => _viewModel.CaretText = e.Text;

    private void OnScreenshotRequested(object? sender, EventArgs e) => CaptureScreenshot();

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.IsSidebarVisible):
                SyncSidebar();
                break;
            case nameof(MainViewModel.IsPreviewVisible):
                SyncPreview();
                break;
            case nameof(MainViewModel.IsSplitVisible):
                SyncSplit();
                break;
            case nameof(MainViewModel.SelectedNote):
                PrimaryEditor.SetSyntax(_viewModel.SelectedNote?.FilePath);
                break;
            case nameof(MainViewModel.SecondaryNote):
                SecondaryEditor.SetSyntax(_viewModel.SecondaryNote?.FilePath);
                break;
        }
    }

    /// <summary>
    /// GridSplitter 拖动会把列宽写成 ColumnDefinition 的本地值并顶掉绑定，
    /// 所以这里在开关切换时显式重设列宽，保证收起后不留空白。
    /// </summary>
    private void SyncSidebar()
    {
        var visible = _viewModel.IsSidebarVisible;
        SidebarColumn.Width = visible ? new GridLength(252) : new GridLength(0);
        SidebarGapColumn.Width = visible ? new GridLength(12) : new GridLength(0);
        SidebarPanel.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        // 收起侧栏后主内容列恢复星号，避免留下被拖动写死的像素宽度
        ContentColumn.Width = new GridLength(1, GridUnitType.Star);
    }

    private void SyncPreview()
    {
        var visible = _viewModel.IsPreviewVisible;
        PreviewSplitterColumn.Width = visible ? new GridLength(12) : new GridLength(0);
        // 重新展开时给一个默认比例，而不是从 0 开始
        PreviewColumn.Width = visible ? new GridLength(0.62, GridUnitType.Star) : new GridLength(0);
        // GridSplitter 会把编辑列写成固定像素，收起后必须恢复星号，否则会留出空白
        EditorColumn.Width = new GridLength(1, GridUnitType.Star);
    }

    private void SyncSplit()
    {
        var visible = _viewModel.IsSplitVisible;
        SplitSplitterColumn.Width = visible ? new GridLength(12) : new GridLength(0);
        SplitColumn.Width = visible ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        // 同理：分屏收起后主编辑区要重新占满
        MainColumn.Width = new GridLength(1, GridUnitType.Star);
    }

    // ---------------- 拖到 0 自动收起 ----------------

    private void OnSidebarSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!ShouldCollapse(e) || !_viewModel.IsSidebarVisible)
        {
            return;
        }

        ScheduleCollapse(() => SidebarPanel.ActualWidth, () => _viewModel.IsSidebarVisible = false);
    }

    private void OnPreviewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!ShouldCollapse(e) || !_viewModel.IsPreviewVisible)
        {
            return;
        }

        ScheduleCollapse(() => PreviewPanel.ActualWidth, () => _viewModel.IsPreviewVisible = false);
    }

    private void OnSplitSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!ShouldCollapse(e) || !_viewModel.IsSplitVisible)
        {
            return;
        }

        ScheduleCollapse(() => SplitPanel.ActualWidth, () => _viewModel.IsSplitVisible = false);
    }

    /// <summary>
    /// 拖动中途先不收面板：面板一旦隐藏，主列还停在 GridSplitter 写死的像素宽度上，
    /// 会闪出一块空白。等松开鼠标、宽度仍在阈值以下时再一次性收起并恢复布局。
    /// </summary>
    private void ScheduleCollapse(Func<double> currentWidth, Action collapse)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };

        void OnTick(object? sender, EventArgs e)
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
            {
                return;
            }

            timer.Stop();
            timer.Tick -= OnTick;

            if (currentWidth() < CollapseWidth)
            {
                collapse();
            }
        }

        timer.Tick += OnTick;
        timer.Start();
    }

    /// <summary>
    /// 只有从阈值以上拖到阈值以下才收起，避免初始化赋值和窗口缩放误触。
    /// </summary>
    private bool ShouldCollapse(SizeChangedEventArgs e)
        => _layoutReady && e.NewSize.Width < CollapseWidth && e.PreviousSize.Width >= CollapseWidth;

    // ---------------- 截图 ----------------

    private void RegisterScreenshotHotkey()
    {
        if (_source is null)
        {
            return;
        }

        UnregisterHotKey(_source.Handle, ScreenshotHotkeyId);

        if (!TryParseHotkey(_viewModel.ScreenshotHotkey, out var modifiers, out var virtualKey))
        {
            _viewModel.StatusText = "截图快捷键格式无效";
            return;
        }

        var registered = RegisterHotKey(_source.Handle, ScreenshotHotkeyId, modifiers, virtualKey);
        _viewModel.StatusText = registered
            ? $"截图快捷键 {_viewModel.ScreenshotHotkey} 已就绪"
            : $"快捷键 {_viewModel.ScreenshotHotkey} 被其他程序占用";
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey && wParam.ToInt32() == ScreenshotHotkeyId)
        {
            CaptureScreenshot();
            handled = true;
        }

        return IntPtr.Zero;
    }

    private async void CaptureScreenshot()
    {
        try
        {
            var restore = WindowState == WindowState.Normal;
            if (restore)
            {
                WindowState = WindowState.Minimized;
            }

            await Task.Delay(220);

            var screen = ScreenCapture.CaptureVirtualScreen();

            if (restore)
            {
                WindowState = WindowState.Normal;
                Activate();
            }

            var overlay = new ScreenshotOverlay(screen) { Owner = this };
            var result = overlay.ShowDialog();

            if (result != true || overlay.SelectedImage is null)
            {
                return;
            }

            var relativePath = AttachmentStore.SaveBitmap(overlay.SelectedImage, "shot");

            try
            {
                Clipboard.SetImage(overlay.SelectedImage);
            }
            catch (Exception)
            {
                // 剪贴板被其他程序占用时忽略，图片仍然会插入便签
            }

            var editor = _viewModel.IsSplitVisible && SecondaryEditor.IsKeyboardFocusWithin
                ? SecondaryEditor
                : PrimaryEditor;

            editor.InsertText($"![]({relativePath})\n");
            _viewModel.StatusText = "截图已插入便签并复制到剪贴板";
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = "截图失败：" + ex.Message;
        }
    }

    private void OnCaptureClick(object sender, RoutedEventArgs e) => CaptureScreenshot();

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SettingsWindow(_viewModel.ScreenshotHotkey) { Owner = this };

        if (dialog.ShowDialog() == true)
        {
            _viewModel.UpdateScreenshotHotkey(dialog.HotkeyText);
            RegisterScreenshotHotkey();
        }
    }

    private static bool TryParseHotkey(string text, out uint modifiers, out uint virtualKey)
    {
        modifiers = 0;
        virtualKey = 0;

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var key = Key.None;

        foreach (var part in parts)
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl":
                    modifiers |= 0x0002;
                    break;
                case "alt":
                    modifiers |= 0x0001;
                    break;
                case "shift":
                    modifiers |= 0x0004;
                    break;
                case "win":
                    modifiers |= 0x0008;
                    break;
                default:
                    if (!Enum.TryParse<Key>(part, true, out key))
                    {
                        return false;
                    }

                    break;
            }
        }

        if (key == Key.None)
        {
            return false;
        }

        virtualKey = (uint)KeyInterop.VirtualKeyFromKey(key);
        return virtualKey != 0;
    }

    // ---------------- 便签列表拖拽 ----------------

    private void OnNoteListPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragOrigin = e.GetPosition(null);
        _dragSource = (ItemsControl.ContainerFromElement(NoteList, e.OriginalSource as DependencyObject)
            as ListBoxItem)?.DataContext as NoteViewModel;
    }

    private void OnNoteListPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement(NoteList, e.OriginalSource as DependencyObject) is ListBoxItem item)
        {
            item.IsSelected = true;
        }
    }

    private void OnNoteListMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || _dragSource is null)
        {
            return;
        }

        // 搜索过滤时列表索引与真实顺序不一致，先禁用排序拖拽，避免顺序错乱
        if (!string.IsNullOrWhiteSpace(_viewModel.SearchText))
        {
            return;
        }

        var delta = e.GetPosition(null) - _dragOrigin;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var note = _dragSource;
        _dragSource = null;

        var data = new DataObject();
        data.SetData(NoteDragFormat, note.Id.ToString());

        // 拖到资源管理器时拿到的就是这个临时文件
        var tempFile = _viewModel.PrepareDragFile(note);
        if (tempFile is not null)
        {
            data.SetData(DataFormats.FileDrop, new[] { tempFile });
        }

        try
        {
            DragDrop.DoDragDrop(NoteList, data, DragDropEffects.Copy | DragDropEffects.Move);
        }
        catch (Exception ex)
        {
            _viewModel.StatusText = "拖拽失败：" + ex.Message;
        }
    }

    private void OnNoteListDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(NoteDragFormat))
        {
            e.Effects = DragDropEffects.Move;
            e.Handled = true;
            return;
        }

        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            return;
        }

        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnNoteListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(NoteDragFormat) is not string idText || !Guid.TryParse(idText, out var id))
        {
            return;
        }

        e.Handled = true;

        var source = _viewModel.Notes.FirstOrDefault(n => n.Id == id);
        if (source is null)
        {
            return;
        }

        var position = e.GetPosition(NoteList);
        var targetIndex = -1;

        for (var i = 0; i < NoteList.Items.Count; i++)
        {
            if (NoteList.ItemContainerGenerator.ContainerFromIndex(i) is not ListBoxItem container)
            {
                continue;
            }

            var bounds = container
                .TransformToAncestor(NoteList)
                .TransformBounds(new Rect(container.RenderSize));

            if (position.Y < bounds.Top + (bounds.Height / 2))
            {
                targetIndex = i;
                break;
            }
        }

        if (targetIndex < 0)
        {
            targetIndex = NoteList.Items.Count - 1;
        }

        await _viewModel.MoveNoteAsync(source, targetIndex);
    }

    // ---------------- 分屏投放 ----------------

    private void OnSplitPanelDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(NoteDragFormat)
            ? DragDropEffects.Move
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void OnSplitPanelDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(NoteDragFormat) is not string idText || !Guid.TryParse(idText, out var id))
        {
            return;
        }

        e.Handled = true;

        var note = _viewModel.Notes.FirstOrDefault(n => n.Id == id);
        if (note is not null)
        {
            _viewModel.ShowInSplit(note);
        }
    }

    // ---------------- 外部文件拖入 ----------------

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) && !e.Data.GetDataPresent(NoteDragFormat)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnWindowFileDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(NoteDragFormat))
        {
            e.Handled = true;
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files)
        {
            return;
        }

        e.Handled = true;

        foreach (var file in files)
        {
            if (File.Exists(file))
            {
                await _viewModel.OpenPathAsync(file);
            }
        }
    }

    // ---------------- 菜单 ----------------

    private void OnExitClick(object sender, RoutedEventArgs e) => Close();

    private void OnFindClick(object sender, RoutedEventArgs e) => PrimaryEditor.OpenSearch();

    private void OnDuplicateLineClick(object sender, RoutedEventArgs e) => PrimaryEditor.DuplicateLine();

    private void OnDeleteLineClick(object sender, RoutedEventArgs e) => PrimaryEditor.DeleteLine();

    private void OnToggleCommentClick(object sender, RoutedEventArgs e) => PrimaryEditor.ToggleComment();

    private void OnAboutClick(object sender, RoutedEventArgs e) => System.Windows.MessageBox.Show(
        "StickyNotes 0.1.0" + Environment.NewLine +
        "WPF + AvalonEdit + Markdig + WebView2" + Environment.NewLine +
        "数据目录：%AppData%\\StickyNotes",
        "关于 StickyNotes",
        System.Windows.MessageBoxButton.OK,
        System.Windows.MessageBoxImage.Information);

    /// <summary>标题栏空白处拖动窗口，双击切换最大化。</summary>
    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized
                ? WindowState.Normal
                : WindowState.Maximized;
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        try
        {
            await _viewModel.ShutdownAsync();
        }
        finally
        {
            if (_source is not null)
            {
                UnregisterHotKey(_source.Handle, ScreenshotHotkeyId);
                _source.RemoveHook(WndProc);
                _source = null;
            }

            _allowClose = true;
            _ = Dispatcher.BeginInvoke(new Action(Close));
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
