namespace StickyNotes.Infrastructure.Storage;

/// <summary>应用数据目录（%AppData%\StickyNotes）。</summary>
public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "StickyNotes");

    public static string DatabasePath => Path.Combine(Root, "notes.db");

    public static string SettingsPath => Path.Combine(Root, "settings.json");

    /// <summary>导出的 Markdown 纯文件目录，方便外部编辑器直接打开。</summary>
    public static string MarkdownDirectory => Path.Combine(Root, "notes");

    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(MarkdownDirectory);
    }
}
