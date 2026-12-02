using StickyNotes.Core.Entities;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace StickyNotes.App.Services;

public static class ThemeService
{
    public static ApplicationTheme Resolve(ThemeMode mode) => mode switch
    {
        ThemeMode.Light => ApplicationTheme.Light,
        ThemeMode.Dark => ApplicationTheme.Dark,
        _ => ApplicationThemeManager.GetSystemTheme() == SystemTheme.Dark
            ? ApplicationTheme.Dark
            : ApplicationTheme.Light
    };

    public static void Apply(ThemeMode mode, BackdropMode backdrop)
    {
        var backdropType = backdrop switch
        {
            BackdropMode.Mica => WindowBackdropType.Mica,
            _ => WindowBackdropType.None
        };

        ApplicationThemeManager.Apply(Resolve(mode), backdropType, true);
    }
}
