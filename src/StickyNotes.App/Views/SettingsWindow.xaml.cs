using System.Windows;
using System.Windows.Input;
using Wpf.Ui.Controls;

namespace StickyNotes.App.Views;

public partial class SettingsWindow : FluentWindow
{
    public SettingsWindow(string hotkey)
    {
        InitializeComponent();

        HotkeyText = hotkey;
        HotkeyBox.Text = hotkey;

        Loaded += (_, _) =>
        {
            HotkeyBox.Focus();
            HotkeyBox.CaretIndex = HotkeyBox.Text.Length;
        };
    }

    public string HotkeyText { get; private set; }

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or Key.None
            or Key.Escape or Key.Tab)
        {
            return;
        }

        var modifiers = Keyboard.Modifiers;
        if (modifiers == ModifierKeys.None)
        {
            return;
        }

        var parts = new List<string>();

        if (modifiers.HasFlag(ModifierKeys.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(ModifierKeys.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(ModifierKeys.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(ModifierKeys.Windows))
        {
            parts.Add("Win");
        }

        parts.Add(key.ToString());

        HotkeyText = string.Join("+", parts);
        HotkeyBox.Text = HotkeyText;
        HotkeyBox.CaretIndex = HotkeyBox.Text.Length;
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void OnCancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
