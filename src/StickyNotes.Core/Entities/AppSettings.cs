namespace StickyNotes.Core.Entities;

public enum ThemeMode
{
    System,
    Light,
    Dark
}

public enum BackdropMode
{
    /// <summary>使用 Windows 11 Mica 材质。</summary>
    Mica,

    /// <summary>纯色/半透明背景，跟随主题。</summary>
    Solid,

    /// <summary>用户自定义背景图片。</summary>
    Image
}

public sealed class AppSettings
{
    public ThemeMode Theme { get; set; } = ThemeMode.System;

    public BackdropMode Backdrop { get; set; } = BackdropMode.Mica;

    public string? BackgroundImagePath { get; set; }

    public bool IsTopmost { get; set; }

    /// <summary>截图快捷键，格式如 Ctrl+Alt+A。</summary>
    public string ScreenshotHotkey { get; set; } = "Ctrl+Alt+A";

    public bool IsSidebarVisible { get; set; } = true;

    public bool IsPreviewVisible { get; set; } = true;

    public bool IsSplitVisible { get; set; }

    public double EditorFontSize { get; set; } = 14;

    public string EditorFontFamily { get; set; } = "Cascadia Mono, Consolas, Microsoft YaHei UI";

    public double WindowWidth { get; set; } = 1180;

    public double WindowHeight { get; set; } = 720;

    public Guid? LastActiveNoteId { get; set; }
}
