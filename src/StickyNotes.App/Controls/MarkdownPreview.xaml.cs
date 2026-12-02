using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using StickyNotes.Infrastructure.Markdown;
using StickyNotes.Infrastructure.Storage;

namespace StickyNotes.App.Controls;

public partial class MarkdownPreview : UserControl
{
    public static readonly DependencyProperty MarkdownProperty = DependencyProperty.Register(
        nameof(Markdown),
        typeof(string),
        typeof(MarkdownPreview),
        new PropertyMetadata(string.Empty, OnContentChanged));

    public static readonly DependencyProperty IsDarkProperty = DependencyProperty.Register(
        nameof(IsDark),
        typeof(bool),
        typeof(MarkdownPreview),
        new PropertyMetadata(false, OnContentChanged));

    private const string VirtualHost = "notes.local";
    private const string BaseUrl = "https://notes.local/";

    private static readonly MarkdownRenderer Renderer = new();

    private readonly DispatcherTimer _renderTimer;
    private bool _ready;
    private bool _documentLoaded;

    public MarkdownPreview()
    {
        InitializeComponent();

        _renderTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _renderTimer.Tick += (_, _) =>
        {
            _renderTimer.Stop();
            Render();
        };

        Loaded += OnLoaded;
    }

    public string Markdown
    {
        get => (string)GetValue(MarkdownProperty);
        set => SetValue(MarkdownProperty, value);
    }

    public bool IsDark
    {
        get => (bool)GetValue(IsDarkProperty);
        set => SetValue(IsDarkProperty, value);
    }

    private static void OnContentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        => ((MarkdownPreview)d).ScheduleRender();

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_ready)
        {
            return;
        }

        try
        {
            var userDataFolder = Path.Combine(AppPaths.Root, "WebView2");
            Directory.CreateDirectory(userDataFolder);

            var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
            await Browser.EnsureCoreWebView2Async(environment);

            var settings = Browser.CoreWebView2!.Settings;
            settings.AreDevToolsEnabled = false;
            settings.IsStatusBarEnabled = false;
            settings.AreDefaultContextMenusEnabled = true;

            // 把数据目录映射成虚拟主机，Markdown 里的 attachments/xxx.png 才能显示
            Browser.CoreWebView2.SetVirtualHostNameToFolderMapping(
                VirtualHost,
                AppPaths.Root,
                CoreWebView2HostResourceAccessKind.Allow);

            _ready = true;
            Render();
        }
        catch (Exception ex)
        {
            Debug.WriteLine("WebView2 初始化失败: " + ex);
        }
    }

    private void ScheduleRender()
    {
        _renderTimer.Stop();
        _renderTimer.Start();
    }

    private async void Render()
    {
        if (!_ready)
        {
            return;
        }

        try
        {
            if (!_documentLoaded)
            {
                Browser.NavigateToString(Renderer.ToHtmlDocument(Markdown ?? string.Empty, IsDark, BaseUrl));
                _documentLoaded = true;
                return;
            }

            var fragment = Renderer.ToHtmlFragment(Markdown ?? string.Empty);
            var theme = IsDark ? "dark" : "light";
            var script =
                "(() => { const y = window.scrollY;" +
                "document.body.innerHTML = " + JsonSerializer.Serialize(fragment) + ";" +
                "document.documentElement.dataset.theme = '" + theme + "';" +
                "window.scrollTo(0, y); })();";

            await Browser.CoreWebView2!.ExecuteScriptAsync(script);
        }
        catch (Exception ex)
        {
            Debug.WriteLine("预览渲染失败: " + ex);
        }
    }
}
