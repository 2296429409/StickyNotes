using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ICSharpCode.AvalonEdit;
using ICSharpCode.AvalonEdit.Highlighting;
using StickyNotes.App.Editor;
using StickyNotes.App.Services;

namespace StickyNotes.App.Controls;

public partial class MarkdownEditor : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text),
        typeof(string),
        typeof(MarkdownEditor),
        new FrameworkPropertyMetadata(
            string.Empty,
            FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            OnTextPropertyChanged));

    private readonly List<int> _findMatches = [];
    private int _findIndex = -1;
    private bool _syncing;

    public MarkdownEditor()
    {
        InitializeComponent();
        ConfigureEditor();

        Editor.TextChanged += OnEditorTextChanged;
        Editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        Editor.PreviewKeyDown += OnEditorPreviewKeyDown;

        // 主题资源缺失时给浮层一个可见底色
        if (FindPanel.Background is null)
        {
            FindPanel.Background = new SolidColorBrush(Color.FromArgb(243, 32, 32, 32));
            FindBox.Foreground = Brushes.White;
            ReplaceBox.Foreground = Brushes.White;
            FindStatus.Foreground = Brushes.White;
        }
    }

    public event EventHandler<CaretPositionEventArgs>? CaretPositionChanged;

    public event EventHandler? ScreenshotRequested;

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public TextEditor EditorControl => Editor;

    public void FocusEditor() => Editor.Focus();

    // ---------------- 查找 / 替换 ----------------

    public void OpenSearch() => ShowFindBar();

    public void ShowFindBar()
    {
        FindPanel.Visibility = Visibility.Visible;

        // VSCode 行为：有选中文本时直接填进查找框
        var selection = Editor.SelectedText;
        if (!string.IsNullOrWhiteSpace(selection) && selection.IndexOf('\n') < 0)
        {
            FindBox.Text = selection;
        }

        FindBox.Focus();
        FindBox.SelectAll();
        Search(keepIndex: false);
    }

    public void ShowReplaceBar()
    {
        ShowFindBar();
        ExpandReplace();
    }

    public void HideFindBar()
    {
        FindPanel.Visibility = Visibility.Collapsed;
        Editor.Focus();
    }

    private void ExpandReplace()
    {
        ReplaceRow.Visibility = Visibility.Visible;
        ReplaceToggle.Content = "▾";
    }

    private void OnToggleReplace(object sender, RoutedEventArgs e)
    {
        if (ReplaceRow.Visibility == Visibility.Visible)
        {
            ReplaceRow.Visibility = Visibility.Collapsed;
            ReplaceToggle.Content = "▸";
            return;
        }

        ExpandReplace();
        ReplaceBox.Focus();
    }

    private void OnFindTextChanged(object sender, TextChangedEventArgs e) => Search(keepIndex: false);

    private void OnFindKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                MoveSelection(Keyboard.Modifiers == ModifierKeys.Shift ? -1 : 1);
                e.Handled = true;
                break;

            case Key.Escape:
                HideFindBar();
                e.Handled = true;
                break;
        }
    }

    private void OnReplaceKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Enter:
                ReplaceCurrent();
                e.Handled = true;
                break;

            case Key.Escape:
                HideFindBar();
                e.Handled = true;
                break;
        }
    }

    private void OnFindNext(object sender, RoutedEventArgs e) => MoveSelection(1);

    private void OnFindPrevious(object sender, RoutedEventArgs e) => MoveSelection(-1);

    private void OnFindClose(object sender, RoutedEventArgs e) => HideFindBar();

    private void OnReplaceClick(object sender, RoutedEventArgs e) => ReplaceCurrent();

    private void OnReplaceAllClick(object sender, RoutedEventArgs e) => ReplaceAll();

    private void Search(bool keepIndex, bool applySelection = true)
    {
        _findMatches.Clear();

        var keyword = FindBox.Text;
        if (keyword.Length == 0)
        {
            _findIndex = -1;
            FindStatus.Text = string.Empty;
            return;
        }

        var text = Editor.Text;
        var start = 0;

        while (start <= text.Length)
        {
            var index = text.IndexOf(keyword, start, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                break;
            }

            _findMatches.Add(index);
            start = index + Math.Max(keyword.Length, 1);
        }

        if (_findMatches.Count == 0)
        {
            _findIndex = -1;
            FindStatus.Text = "0/0";
            return;
        }

        _findIndex = keepIndex ? Math.Clamp(_findIndex, 0, _findMatches.Count - 1) : 0;

        if (applySelection)
        {
            ApplySelection();
        }
    }

    private void MoveSelection(int delta)
    {
        if (_findMatches.Count == 0)
        {
            return;
        }

        _findIndex = ((_findIndex + delta) % _findMatches.Count + _findMatches.Count) % _findMatches.Count;
        ApplySelection();
    }

    private void ApplySelection()
    {
        if (_findIndex < 0 || _findIndex >= _findMatches.Count)
        {
            return;
        }

        var offset = _findMatches[_findIndex];
        Editor.Select(offset, FindBox.Text.Length);
        Editor.ScrollToLine(Editor.Document.GetLineByOffset(offset).LineNumber);
        FindStatus.Text = $"{_findIndex + 1}/{_findMatches.Count}";
    }

    /// <summary>替换当前匹配，然后跳到它后面的下一个。</summary>
    private void ReplaceCurrent()
    {
        var keyword = FindBox.Text;
        if (keyword.Length == 0 || _findMatches.Count == 0 || _findIndex < 0 || _findIndex >= _findMatches.Count)
        {
            return;
        }

        var offset = _findMatches[_findIndex];
        if (offset + keyword.Length > Editor.Document.TextLength)
        {
            return;
        }

        var replacement = ReplaceBox.Text;
        Editor.Document.Replace(offset, keyword.Length, replacement);

        var resume = offset + replacement.Length;
        Search(keepIndex: false, applySelection: false);

        if (_findMatches.Count == 0)
        {
            FindStatus.Text = "0/0";
            return;
        }

        var next = _findMatches.FindIndex(m => m >= resume);
        _findIndex = next >= 0 ? next : 0;
        ApplySelection();
    }

    private void ReplaceAll()
    {
        var keyword = FindBox.Text;
        if (keyword.Length == 0)
        {
            return;
        }

        var replacement = ReplaceBox.Text;
        var regex = new Regex(Regex.Escape(keyword), RegexOptions.IgnoreCase);
        var count = 0;

        var result = regex.Replace(Editor.Text, _ =>
        {
            count++;
            return replacement;
        });

        if (count == 0)
        {
            FindStatus.Text = "0/0";
            return;
        }

        Editor.Document.Replace(0, Editor.Document.TextLength, result);
        Search(keepIndex: false, applySelection: false);
        FindStatus.Text = $"已替换 {count} 处";
    }

    // ---------------- 编辑操作 ----------------

    /// <summary>在光标处插入文本（截图、粘贴图片都走这里）。</summary>
    public void InsertText(string text)
    {
        var start = Editor.SelectionStart;
        var length = Editor.SelectionLength;

        Editor.Document.Replace(start, length, text);
        Editor.Select(start + text.Length, 0);
        Editor.Focus();
    }

    /// <summary>按文件扩展名切换语法高亮，未知类型则关闭高亮。</summary>
    public void SetSyntax(string? filePath)
    {
        var name = DetectSyntax(filePath);
        Editor.SyntaxHighlighting = name is null ? null : HighlightingManager.Instance.GetDefinition(name);
    }

    private static string? DetectSyntax(string? filePath)
    {
        var extension = Path.GetExtension(filePath ?? string.Empty).ToLowerInvariant();

        return extension switch
        {
            ".md" or ".markdown" => "MarkDown",
            ".json" => "Json",
            ".xml" or ".xaml" or ".config" or ".csproj" or ".props" or ".targets" => "XML",
            ".html" or ".htm" => "HTML",
            ".css" => "CSS",
            ".js" or ".ts" => "JavaScript",
            ".java" => "Java",
            ".cs" => "C#",
            ".py" => "Python",
            ".ps1" or ".psm1" => "PowerShell",
            ".c" or ".h" or ".cpp" or ".hpp" => "C++",
            ".php" => "PHP",
            ".vb" => "VB",
            ".patch" or ".diff" => "Patch",
            ".tex" => "TeX",
            _ => null
        };
    }

    public void DuplicateLine() => IdeaKeymap.DuplicateLine(Editor);

    public void DeleteLine() => IdeaKeymap.DeleteLine(Editor);

    public void ToggleComment() => IdeaKeymap.ToggleComment(Editor);

    private void OnEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F)
        {
            ShowFindBar();
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.H)
        {
            ShowReplaceBar();
            e.Handled = true;
            return;
        }

        if (e.Key != Key.V || Keyboard.Modifiers != ModifierKeys.Control)
        {
            return;
        }

        if (TryInsertClipboardImage())
        {
            e.Handled = true;
        }
    }

    private void OnContextPaste(object sender, RoutedEventArgs e)
    {
        if (!TryInsertClipboardImage())
        {
            Editor.Paste();
        }
    }

    private void OnContextScreenshot(object sender, RoutedEventArgs e)
        => ScreenshotRequested?.Invoke(this, EventArgs.Empty);

    private bool TryInsertClipboardImage()
    {
        try
        {
            if (!Clipboard.ContainsImage())
            {
                return false;
            }

            var image = Clipboard.GetImage();
            if (image is null)
            {
                return false;
            }

            var relativePath = AttachmentStore.SaveBitmap(image, "paste");
            InsertText($"![]({relativePath})\n");
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // ---------------- 绑定与初始化 ----------------

    private static void OnTextPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not MarkdownEditor control || control._syncing)
        {
            return;
        }

        var text = e.NewValue as string ?? string.Empty;
        if (control.Editor.Text == text)
        {
            return;
        }

        control._syncing = true;
        try
        {
            var caret = control.Editor.CaretOffset;
            control.Editor.Text = text;
            control.Editor.CaretOffset = Math.Min(caret, control.Editor.Text.Length);
        }
        finally
        {
            control._syncing = false;
        }
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        try
        {
            SetCurrentValue(TextProperty, Editor.Text);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        var caret = Editor.TextArea.Caret;
        CaretPositionChanged?.Invoke(this, new CaretPositionEventArgs(caret.Line, caret.Column));
    }

    private void ConfigureEditor()
    {
        Editor.Options.ConvertTabsToSpaces = true;
        Editor.Options.IndentationSize = 4;
        Editor.Options.HighlightCurrentLine = true;
        Editor.Options.EnableHyperlinks = false;
        Editor.Options.EnableEmailHyperlinks = false;
        Editor.Options.AllowScrollBelowDocument = true;

        var view = Editor.TextArea.TextView;
        view.CurrentLineBackground = new SolidColorBrush(Color.FromArgb(24, 128, 128, 128));
        view.CurrentLineBorder = new Pen(Brushes.Transparent, 0);

        var definition = HighlightingManager.Instance.GetDefinition("MarkDown")
                         ?? HighlightingManager.Instance.GetDefinition("Markdown");
        if (definition is not null)
        {
            Editor.SyntaxHighlighting = definition;
        }

        IdeaKeymap.Attach(Editor);
    }
}

public sealed class CaretPositionEventArgs(int line, int column) : EventArgs
{
    public int Line { get; } = line;

    public int Column { get; } = column;

    public string Text => $"行 {Line}, 列 {Column}";
}
