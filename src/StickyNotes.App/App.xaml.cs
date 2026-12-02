using System.IO;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using StickyNotes.App.ViewModels;
using StickyNotes.App.Views;
using StickyNotes.Application.Diff;
using StickyNotes.Application.Notes;
using StickyNotes.Core.Abstractions;
using StickyNotes.Infrastructure.Markdown;
using StickyNotes.Infrastructure.Storage;
using StickyNotes.Infrastructure.Word;

namespace StickyNotes.App;

public partial class App : System.Windows.Application
{
    private readonly IHost _host;

    public App()
    {
        var builder = Host.CreateApplicationBuilder();

        builder.Services.AddSingleton<INoteStore>(_ => new SqliteNoteStore(AppPaths.DatabasePath));
        builder.Services.AddSingleton<ISettingsStore>(_ => new JsonSettingsStore(AppPaths.SettingsPath));
        builder.Services.AddSingleton<IMarkdownRenderer, MarkdownRenderer>();
        builder.Services.AddSingleton<NoteService>();
        builder.Services.AddSingleton<ITextDiffService, TextDiffService>();
        builder.Services.AddSingleton<IWordExporter, WordExporter>();
        builder.Services.AddSingleton<MainViewModel>();
        builder.Services.AddSingleton<MainWindow>();

        _host = builder.Build();

        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    /// <summary>通过「打开方式」或命令行传入的文件。</summary>
    public static IReadOnlyList<string> StartupFiles { get; private set; } = [];

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        StartupFiles = e.Args
            .Where(argument => !string.IsNullOrWhiteSpace(argument))
            .Where(File.Exists)
            .ToArray();

        AppPaths.EnsureCreated();
        _host.Start();

        var window = _host.Services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _host.StopAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
        _host.Dispose();
        base.OnExit(e);
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            "发生未处理的异常：" + Environment.NewLine + e.Exception.Message,
            "StickyNotes",
            MessageBoxButton.OK,
            MessageBoxImage.Error);

        e.Handled = true;
    }
}
