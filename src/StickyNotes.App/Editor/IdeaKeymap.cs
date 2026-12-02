using System.Windows.Input;
using ICSharpCode.AvalonEdit;

namespace StickyNotes.App.Editor;

/// <summary>
/// 把 IntelliJ IDEA 的核心编辑键位挂到 AvalonEdit 上：
/// Ctrl+D 复制行、Ctrl+Y 删除行、Alt+Shift+↑/↓ 移动行、
/// Ctrl+/ 切换注释、Ctrl+W / Ctrl+Shift+W 扩展或收缩选区。
/// </summary>
public static class IdeaKeymap
{
    public static void Attach(TextEditor editor)
    {
        editor.TextArea.PreviewKeyDown += (_, e) => Handle(editor, e);
    }

    private static void Handle(TextEditor editor, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;

        if (modifiers == ModifierKeys.Control)
        {
            switch (key)
            {
                case Key.D:
                    DuplicateLine(editor);
                    e.Handled = true;
                    break;
                case Key.Y:
                    DeleteLine(editor);
                    e.Handled = true;
                    break;
                case Key.OemQuestion:
                case Key.Divide:
                    ToggleComment(editor);
                    e.Handled = true;
                    break;
                case Key.W:
                    ExpandSelection(editor, expand: true);
                    e.Handled = true;
                    break;
            }

            return;
        }

        if (modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (key == Key.W)
            {
                ExpandSelection(editor, expand: false);
                e.Handled = true;
            }

            return;
        }

        if (modifiers == (ModifierKeys.Alt | ModifierKeys.Shift) && (key == Key.Up || key == Key.Down))
        {
            MoveLine(editor, key == Key.Up ? -1 : 1);
            e.Handled = true;
        }
    }

    public static void DuplicateLine(TextEditor editor)
    {
        var document = editor.Document;
        var line = document.GetLineByOffset(editor.CaretOffset);
        var text = document.GetText(line);
        document.Insert(line.EndOffset, "\n" + text);
    }

    public static void DeleteLine(TextEditor editor)
    {
        var document = editor.Document;
        if (document.LineCount <= 1)
        {
            document.Text = string.Empty;
            return;
        }

        var line = document.GetLineByOffset(editor.CaretOffset);
        var start = line.Offset;
        var end = line.EndOffset + line.DelimiterLength;

        if (line.DelimiterLength == 0 && start > 0)
        {
            start -= 1;
        }

        document.Remove(start, end - start);
    }

    private static void MoveLine(TextEditor editor, int direction)
    {
        var document = editor.Document;
        var line = document.GetLineByOffset(editor.CaretOffset);
        var targetNumber = line.LineNumber + direction;

        if (targetNumber < 1 || targetNumber > document.LineCount)
        {
            return;
        }

        var target = document.GetLineByNumber(targetNumber);
        var currentText = document.GetText(line);
        var targetText = document.GetText(target);
        var caretColumn = Math.Min(editor.CaretOffset - line.Offset, currentText.Length);

        document.BeginUpdate();
        try
        {
            if (direction < 0)
            {
                document.Replace(target.Offset, line.EndOffset - target.Offset, currentText + "\n" + targetText);
                editor.CaretOffset = target.Offset + caretColumn;
            }
            else
            {
                document.Replace(line.Offset, target.EndOffset - line.Offset, targetText + "\n" + currentText);
                editor.CaretOffset = target.Offset + caretColumn;
            }
        }
        finally
        {
            document.EndUpdate();
        }
    }

    public static void ToggleComment(TextEditor editor)
    {
        var document = editor.Document;
        if (document.TextLength == 0)
        {
            return;
        }

        var selectionStart = editor.SelectionStart;
        var selectionEnd = selectionStart + editor.SelectionLength;
        var first = document.GetLineByOffset(selectionStart).LineNumber;
        var last = document.GetLineByOffset(
            Math.Clamp(selectionEnd > selectionStart ? selectionEnd - 1 : selectionStart, 0, document.TextLength)).LineNumber;

        var allCommented = true;
        for (var number = first; number <= last; number++)
        {
            var text = document.GetText(document.GetLineByNumber(number)).TrimStart();
            if (!text.StartsWith("<!--", StringComparison.Ordinal))
            {
                allCommented = false;
                break;
            }
        }

        document.BeginUpdate();
        try
        {
            for (var number = last; number >= first; number--)
            {
                var line = document.GetLineByNumber(number);
                var text = document.GetText(line);

                if (allCommented)
                {
                    var updated = text;
                    var openIndex = updated.IndexOf("<!--", StringComparison.Ordinal);
                    if (openIndex >= 0)
                    {
                        updated = updated.Remove(openIndex, 4);
                    }

                    var closeIndex = updated.LastIndexOf("-->", StringComparison.Ordinal);
                    if (closeIndex >= 0)
                    {
                        updated = updated.Remove(closeIndex, 3);
                    }

                    document.Replace(line.Offset, line.Length, updated.TrimEnd());
                }
                else
                {
                    var indent = text.Length - text.TrimStart().Length;
                    document.Insert(line.Offset + indent, "<!-- ");

                    var updatedLine = document.GetLineByNumber(number);
                    document.Insert(updatedLine.Offset + updatedLine.Length, " -->");
                }
            }
        }
        finally
        {
            document.EndUpdate();
        }
    }

    private static void ExpandSelection(TextEditor editor, bool expand)
    {
        var document = editor.Document;
        if (document.TextLength == 0)
        {
            return;
        }

        var start = editor.SelectionStart;
        var length = editor.SelectionLength;
        var end = start + length;

        if (!expand)
        {
            if (length == 0)
            {
                return;
            }

            var startLine = document.GetLineByOffset(start);
            var endLine = document.GetLineByOffset(Math.Max(start, end - 1));

            if (startLine.LineNumber != endLine.LineNumber)
            {
                editor.Select(startLine.Offset, startLine.Length);
                return;
            }

            if (length >= startLine.Length)
            {
                SelectWord(editor, start);
                return;
            }

            editor.Select(start, 0);
            return;
        }

        if (length == 0)
        {
            SelectWord(editor, start);
            return;
        }

        var firstLine = document.GetLineByOffset(start);
        var lastLine = document.GetLineByOffset(Math.Max(start, end - 1));

        if (firstLine.LineNumber == lastLine.LineNumber)
        {
            editor.Select(firstLine.Offset, firstLine.Length);
            return;
        }

        var first = firstLine.LineNumber;
        var last = lastLine.LineNumber;

        while (first > 1 && document.GetLineByNumber(first - 1).Length > 0)
        {
            first--;
        }

        while (last < document.LineCount && document.GetLineByNumber(last + 1).Length > 0)
        {
            last++;
        }

        var from = document.GetLineByNumber(first).Offset;
        var to = document.GetLineByNumber(last).EndOffset;

        if (from == firstLine.Offset && to == lastLine.EndOffset)
        {
            editor.SelectAll();
            return;
        }

        editor.Select(from, to - from);
    }

    private static void SelectWord(TextEditor editor, int offset)
    {
        var text = editor.Text;
        if (text.Length == 0)
        {
            return;
        }

        offset = Math.Clamp(offset, 0, text.Length - 1);

        if (!IsWordChar(text[offset]))
        {
            var probe = offset;
            while (probe < text.Length && !IsWordChar(text[probe]))
            {
                probe++;
            }

            if (probe >= text.Length)
            {
                return;
            }

            offset = probe;
        }

        var begin = offset;
        var end = offset;

        while (begin > 0 && IsWordChar(text[begin - 1]))
        {
            begin--;
        }

        while (end < text.Length && IsWordChar(text[end]))
        {
            end++;
        }

        editor.Select(begin, end - begin);
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c is '_' or '-';
}
