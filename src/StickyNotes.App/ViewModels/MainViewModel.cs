using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Data;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using StickyNotes.App.Services;
using StickyNotes.Application.Notes;
using StickyNotes.Core.Abstractions;
using StickyNotes.Core.Entities;
using StickyNotes.Core.IO;
using StickyNotes.Infrastructure.Storage;
using Wpf.Ui.Appearance;

namespace StickyNotes.App.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private const string WelcomeContent =
        """
        # 欢迎使用 StickyNotes

        这是一个轻量级 Markdown 便签本。

        ## 快捷键（IDEA 风格）

        | 快捷键 | 功能 |
        | --- | --- |
        | `Ctrl + D` | 复制当前行 |
        | `Ctrl + Y` | 删除当前行 |
        | `Alt + Shift + ↑ / ↓` | 上下移动行 |
        | `Ctrl + /` | 切换注释 |
        | `Ctrl + W` / `Ctrl + Shift + W` | 扩展 / 收缩选区 |
        | `Ctrl + F` | 查找替换 |

        ## 图片与导出

        - `Ctrl + V` 可以直接把剪贴板里的图片粘贴进来
        - 「编辑 → 插入截图」或全局快捷键截图后自动插入
        - 「文件 → 导出为 Word」会生成带自动目录的 docx

        ## 使用提示

        - 顶部菜单「文件 → 打开文件」或直接把 `.md` / `.txt` 拖进窗口
        - 打开的文件编辑后会自动回写原文件
        - 左侧列表可拖动排序，也可拖到右侧分屏或拖到资源管理器导出
        - 列表项右键可另存为、关闭、删除或打开所在文件夹
        - 数据目录：`%AppData%\StickyNotes`

        > 把这里当成草稿纸，随手写点东西吧。
        """;

    private readonly NoteService _noteService;
    private readonly ISettingsStore _settingsStore;
    private readonly IWordExporter _wordExporter;
    private readonly DispatcherTimer _saveTimer;
    private readonly SemaphoreSlim _saveLock = new(1, 1);
    private readonly SemaphoreSlim _settingsLock = new(1, 1);
    private AppSettings _settings = new();
    private bool _initialized;
    private bool _closing;

    public ObservableCollection<NoteViewModel> Notes { get; } = [];

    /// <summary>过滤后的列表视图，供左侧搜索框使用。</summary>
    public ICollectionView NotesView { get; }

    [ObservableProperty] private NoteViewModel? _selectedNote;
    [ObservableProperty] private NoteViewModel? _secondaryNote;
    [ObservableProperty] private bool _isSidebarVisible = true;
    [ObservableProperty] private bool _isPreviewVisible = true;
    [ObservableProperty] private bool _isSplitVisible;
    [ObservableProperty] private bool _isTopmost;
    [ObservableProperty] private bool _isDarkTheme;
    [ObservableProperty] private ThemeMode _theme = ThemeMode.System;
    [ObservableProperty] private string _statusText = "就绪";
    [ObservableProperty] private string _wordCountText = "0 字符";
    [ObservableProperty] private string _caretText = "行 1, 列 1";
    [ObservableProperty] private string _screenshotHotkey = "Ctrl+Alt+A";
    [ObservableProperty] private string _searchText = string.Empty;

    public MainViewModel(
        NoteService noteService,
        ISettingsStore settingsStore,
        IWordExporter wordExporter)
    {
        _noteService = noteService;
        _settingsStore = settingsStore;
        _wordExporter = wordExporter;

        NotesView = CollectionViewSource.GetDefaultView(Notes);
        NotesView.Filter = FilterNote;

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += async (_, _) =>
        {
            try
            {
                await SaveDirtyAsync();
            }
            catch (Exception ex)
            {
                StatusText = "保存失败：" + ex.Message;
            }
        };
    }

    public string ThemeLabel => Theme switch
    {
        ThemeMode.Light => "浅色",
        ThemeMode.Dark => "深色",
        _ => "跟随系统"
    };

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _settings = await _settingsStore.LoadAsync();

        Theme = _settings.Theme;
        IsSidebarVisible = _settings.IsSidebarVisible;
        IsPreviewVisible = _settings.IsPreviewVisible;
        IsSplitVisible = _settings.IsSplitVisible;
        IsTopmost = _settings.IsTopmost;
        ScreenshotHotkey = _settings.ScreenshotHotkey;
        ApplyTheme();

        var notes = await _noteService.LoadAllAsync();
        if (notes.Count == 0)
        {
            var welcome = _noteService.Create(WelcomeContent);
            await _noteService.SaveAsync(welcome);
            notes = [welcome];
        }
        else if (notes.Count > 1 && notes.All(n => n.SortOrder == 0))
        {
            // 旧库没有排序位，按当前展示顺序固化一次
            for (var i = 0; i < notes.Count; i++)
            {
                notes[i].SortOrder = i;
                await _noteService.UpdateOrderAsync(notes[i], i);
            }
        }

        foreach (var note in notes)
        {
            Notes.Add(CreateViewModel(note));
        }

        SelectedNote = _settings.LastActiveNoteId is { } lastId
            ? Notes.FirstOrDefault(n => n.Id == lastId) ?? Notes.FirstOrDefault()
            : Notes.FirstOrDefault();

        if (IsSplitVisible)
        {
            SecondaryNote = Notes.FirstOrDefault(n => n.Id != SelectedNote?.Id);
        }

        UpdateWordCount();
        StatusText = $"已加载 {Notes.Count} 条便签";
    }

    public async Task ShutdownAsync()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        _saveTimer.Stop();

        try
        {
            await SaveDirtyAsync();
            _settings.Theme = Theme;
            _settings.IsSidebarVisible = IsSidebarVisible;
            _settings.IsPreviewVisible = IsPreviewVisible;
            _settings.IsSplitVisible = IsSplitVisible;
            _settings.IsTopmost = IsTopmost;
            _settings.ScreenshotHotkey = ScreenshotHotkey;
            _settings.LastActiveNoteId = SelectedNote?.Id;
            await SaveSettingsAsync();
        }
        catch (Exception ex)
        {
            StatusText = "退出保存失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private async Task NewNoteAsync()
    {
        var note = _noteService.Create();
        note.SortOrder = Notes.Count == 0 ? 0 : Notes.Min(n => n.SortOrder) - 1;

        await _noteService.SaveAsync(note);

        var viewModel = CreateViewModel(note);
        Notes.Insert(0, viewModel);
        SelectedNote = viewModel;
        StatusText = "已新建便签";
    }

    /// <summary>关闭：从列表和数据库移除，但保留本地文件。</summary>
    [RelayCommand]
    private async Task CloseNoteAsync()
    {
        if (SelectedNote is not { } target)
        {
            return;
        }

        var name = target.FileBadge;
        await RemoveNoteAsync(target, deleteFile: false);
        StatusText = string.IsNullOrEmpty(name) ? "已关闭便签" : $"已关闭 {name}（原文件保留）";
    }

    /// <summary>删除：移除记录，并可选择同时删除本地文件。</summary>
    [RelayCommand]
    private async Task DeleteNoteAsync()
    {
        if (SelectedNote is not { } target)
        {
            return;
        }

        var deleteFile = false;
        if (target.HasFile)
        {
            var answer = System.Windows.MessageBox.Show(
                $"同时删除本地文件吗？{Environment.NewLine}{target.FilePath}",
                "删除便签",
                System.Windows.MessageBoxButton.YesNoCancel,
                System.Windows.MessageBoxImage.Warning);

            if (answer == System.Windows.MessageBoxResult.Cancel)
            {
                return;
            }

            deleteFile = answer == System.Windows.MessageBoxResult.Yes;
        }

        await RemoveNoteAsync(target, deleteFile);
        StatusText = deleteFile ? "已删除便签与本地文件" : "已删除便签";
    }

    [RelayCommand]
    private void OpenContainingFolder()
    {
        if (SelectedNote?.FilePath is not { Length: > 0 } path)
        {
            StatusText = "该便签没有关联文件";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"")
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusText = "打开文件夹失败：" + ex.Message;
        }
    }

    /// <summary>用系统「打开方式」对话框选择其他应用打开关联文件。</summary>
    [RelayCommand]
    private void OpenWithExternalApp()
    {
        if (SelectedNote?.FilePath is not { Length: > 0 } path)
        {
            StatusText = "该便签没有关联文件，请先另存为";
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Verb = "openas"
            });
            StatusText = "已打开「打开方式」对话框";
        }
        catch (Exception)
        {
            try
            {
                Process.Start("rundll32.exe", $"shell32.dll,OpenAs_RunDLL \"{path}\"");
                StatusText = "已打开「打开方式」对话框";
            }
            catch (Exception ex)
            {
                StatusText = "打开失败：" + ex.Message;
            }
        }
    }

    [RelayCommand]
    private async Task OpenFileAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = "打开文本文件",
            Filter = "Markdown (*.md;*.markdown)|*.md;*.markdown|"
                     + "文本 (*.txt;*.log;*.csv)|*.txt;*.log;*.csv|"
                     + "代码 / 配置 (*.json;*.xml;*.yml;*.yaml;*.java;*.cs;*.js;*.ts;*.html;*.css;*.py;*.ps1;*.ini;*.toml)|"
                     + "*.json;*.xml;*.yml;*.yaml;*.java;*.cs;*.js;*.ts;*.html;*.css;*.py;*.ps1;*.ini;*.toml|"
                     + "所有文件 (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        foreach (var file in dialog.FileNames)
        {
            await OpenPathAsync(file);
        }
    }

    [RelayCommand]
    private async Task SaveAsAsync()
    {
        if (SelectedNote is not { } target)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "另存为",
            Filter = "Markdown (*.md)|*.md|文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*",
            FileName = SanitizeFileName(target.Title) + ".md",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            var model = target.ToModel();
            await _noteService.SaveAsAsync(model, dialog.FileName);
            target.AttachFile(model.FilePath);
            target.IsDirty = false;
            StatusText = "已另存为 " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception ex)
        {
            StatusText = "另存为失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private async Task SaveNowAsync()
    {
        if (SelectedNote is { } target)
        {
            target.IsDirty = true;
        }

        await SaveDirtyAsync();
    }

    [RelayCommand]
    private async Task ExportWordAsync()
    {
        if (SelectedNote is not { } target)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "导出为 Word",
            Filter = "Word 文档 (*.docx)|*.docx",
            FileName = SanitizeFileName(target.Title) + ".docx",
            AddExtension = true,
            OverwritePrompt = true
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            StatusText = "正在导出 Word…";

            var baseDirectory = target.FilePath is { Length: > 0 } filePath
                ? Path.GetDirectoryName(filePath) ?? AppPaths.Root
                : AppPaths.Root;

            await _wordExporter.ExportAsync(target.Content, dialog.FileName, target.Title, baseDirectory);
            StatusText = "已导出 " + Path.GetFileName(dialog.FileName);
        }
        catch (Exception ex)
        {
            StatusText = "导出失败：" + ex.Message;
        }
    }

    [RelayCommand]
    private void SetTheme(string? mode) => Theme = mode switch
    {
        "Light" => ThemeMode.Light,
        "Dark" => ThemeMode.Dark,
        _ => ThemeMode.System
    };

    /// <summary>更新截图快捷键并落盘。</summary>
    public void UpdateScreenshotHotkey(string hotkey)
    {
        ScreenshotHotkey = string.IsNullOrWhiteSpace(hotkey) ? "Ctrl+Alt+A" : hotkey;
        _settings.ScreenshotHotkey = ScreenshotHotkey;
        PersistSettingsQuietly();
    }

    /// <summary>打开指定路径的文本文件（也用于拖放）。</summary>
    public async Task OpenPathAsync(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);

            if (!File.Exists(fullPath))
            {
                StatusText = "文件不存在：" + fullPath;
                return;
            }

            var existing = Notes.FirstOrDefault(n =>
                n.HasFile && string.Equals(n.FilePath, fullPath, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                var note = await _noteService.OpenFileAsync(fullPath);
                note.SortOrder = Notes.Count == 0 ? 0 : Notes.Min(n => n.SortOrder) - 1;
                await _noteService.SaveAsync(note);

                existing = CreateViewModel(note);
                Notes.Insert(0, existing);
            }

            SelectedNote = existing;
            StatusText = $"已打开 {Path.GetFileName(fullPath)}";
        }
        catch (Exception ex)
        {
            StatusText = "打开失败：" + ex.Message;
        }
    }

    /// <summary>拖动排序后落库。</summary>
    public async Task MoveNoteAsync(NoteViewModel note, int targetIndex)
    {
        var oldIndex = Notes.IndexOf(note);
        if (oldIndex < 0)
        {
            return;
        }

        targetIndex = Math.Clamp(targetIndex, 0, Notes.Count - 1);
        if (targetIndex == oldIndex)
        {
            return;
        }

        Notes.Move(oldIndex, targetIndex);
        await PersistOrderAsync();
    }

    /// <summary>拖到右分屏。</summary>
    public void ShowInSplit(NoteViewModel note)
    {
        IsSplitVisible = true;
        SecondaryNote = note;
        StatusText = $"右侧显示 {note.Title}";
    }

    /// <summary>拖出窗口时生成的临时文件，交给资源管理器复制。</summary>
    public string? PrepareDragFile(NoteViewModel note)
    {
        try
        {
            var directory = Path.Combine(Path.GetTempPath(), "StickyNotesDrag");
            if (Directory.Exists(directory))
            {
                foreach (var old in Directory.GetFiles(directory))
                {
                    try
                    {
                        File.Delete(old);
                    }
                    catch (IOException)
                    {
                    }
                }
            }
            else
            {
                Directory.CreateDirectory(directory);
            }

            var path = Path.Combine(directory, SanitizeFileName(note.Title) + ".md");
            File.WriteAllText(path, note.Content, FileEncodings.Get(note.EncodingName));
            return path;
        }
        catch (Exception ex)
        {
            StatusText = "准备导出文件失败：" + ex.Message;
            return null;
        }
    }

    private async Task PersistOrderAsync()
    {
        await _saveLock.WaitAsync();
        try
        {
            for (var i = 0; i < Notes.Count; i++)
            {
                await _noteService.UpdateOrderAsync(Notes[i].ToModel(), i);
            }
        }
        catch (Exception ex)
        {
            StatusText = "排序保存失败：" + ex.Message;
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private async Task RemoveNoteAsync(NoteViewModel target, bool deleteFile)
    {
        if (deleteFile && target.FilePath is { Length: > 0 } path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                StatusText = "文件删除失败：" + ex.Message;
            }
        }

        await _noteService.DeleteAsync(target.Id);
        target.PropertyChanged -= OnNotePropertyChanged;
        Notes.Remove(target);

        SelectedNote = Notes.FirstOrDefault();

        if (SecondaryNote is not null && !Notes.Contains(SecondaryNote))
        {
            SecondaryNote = Notes.FirstOrDefault(n => n.Id != SelectedNote?.Id);
        }
    }

    private NoteViewModel CreateViewModel(Note note)
    {
        var viewModel = new NoteViewModel(note);
        viewModel.PropertyChanged += OnNotePropertyChanged;
        return viewModel;
    }

    private void OnNotePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not nameof(NoteViewModel.Content))
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();

        if (ReferenceEquals(sender, SelectedNote))
        {
            UpdateWordCount();
        }
    }

    private async Task SaveDirtyAsync()
    {
        _saveTimer.Stop();
        await _saveLock.WaitAsync();
        try
        {
            var dirty = Notes.Where(n => n.IsDirty).ToArray();
            if (dirty.Length == 0)
            {
                return;
            }

            foreach (var viewModel in dirty)
            {
                viewModel.IsDirty = false;
                var model = viewModel.ToModel();
                await _noteService.SaveAsync(model);
                viewModel.UpdatedAt = model.UpdatedAt;
            }

            StatusText = $"已自动保存 {DateTime.Now:HH:mm:ss}";
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private Task SaveSettingsAsync() => SaveSettingsCoreAsync();

    private async Task SaveSettingsCoreAsync()
    {
        await _settingsLock.WaitAsync();
        try
        {
            await _settingsStore.SaveAsync(_settings);
        }
        catch (Exception ex)
        {
            StatusText = "设置保存失败：" + ex.Message;
        }
        finally
        {
            _settingsLock.Release();
        }
    }

    private void ApplyTheme()
    {
        ThemeService.Apply(Theme, _settings.Backdrop);
        IsDarkTheme = ThemeService.Resolve(Theme) == ApplicationTheme.Dark;
    }

    private void UpdateWordCount()
    {
        var content = SelectedNote?.Content ?? string.Empty;
        WordCountText = $"{content.Length} 字符";
    }

    private void PersistSettingsQuietly()
    {
        if (!_closing)
        {
            _ = SaveSettingsAsync();
        }
    }

    private static string SanitizeFileName(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0)
        {
            trimmed = "未命名便签";
        }

        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            trimmed = trimmed.Replace(invalid, '_');
        }

        return trimmed.Length <= 60 ? trimmed : trimmed[..60];
    }

    partial void OnSearchTextChanged(string value)
    {
        NotesView.Refresh();

        // 当前便签被过滤掉时自动选第一个可见项，避免编辑区突然空掉
        if (SelectedNote is { } current && NotesView.Contains(current))
        {
            return;
        }

        if (NotesView.Cast<NoteViewModel>().FirstOrDefault() is { } first)
        {
            SelectedNote = first;
        }
    }

    private bool FilterNote(object item)
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        if (item is not NoteViewModel note)
        {
            return false;
        }

        var keyword = SearchText.Trim();

        return note.ListTitle.Contains(keyword, StringComparison.OrdinalIgnoreCase)
               || note.Title.Contains(keyword, StringComparison.OrdinalIgnoreCase)
               || note.Content.Contains(keyword, StringComparison.OrdinalIgnoreCase);
    }

    partial void OnSelectedNoteChanged(NoteViewModel? value)
    {
        _settings.LastActiveNoteId = value?.Id;
        UpdateWordCount();
        PersistSettingsQuietly();
    }

    partial void OnIsSidebarVisibleChanged(bool value)
    {
        _settings.IsSidebarVisible = value;
        PersistSettingsQuietly();
    }

    partial void OnIsPreviewVisibleChanged(bool value)
    {
        _settings.IsPreviewVisible = value;
        PersistSettingsQuietly();
    }

    partial void OnIsSplitVisibleChanged(bool value)
    {
        _settings.IsSplitVisible = value;

        if (value && SecondaryNote is null)
        {
            SecondaryNote = Notes.FirstOrDefault(n => n.Id != SelectedNote?.Id) ?? SelectedNote;
        }

        PersistSettingsQuietly();
    }

    partial void OnIsTopmostChanged(bool value)
    {
        _settings.IsTopmost = value;
        PersistSettingsQuietly();
    }

    partial void OnThemeChanged(ThemeMode value)
    {
        ApplyTheme();
        OnPropertyChanged(nameof(ThemeLabel));
        _settings.Theme = value;
        PersistSettingsQuietly();
    }
}
