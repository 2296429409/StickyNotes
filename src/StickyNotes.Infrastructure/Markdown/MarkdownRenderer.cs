using System.Text;
using Markdig;
using StickyNotes.Core.Abstractions;

namespace StickyNotes.Infrastructure.Markdown;

public sealed class MarkdownRenderer : IMarkdownRenderer
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseAdvancedExtensions()
        .UseSoftlineBreakAsHardlineBreak()
        .Build();

    public string ToHtmlFragment(string markdown)
        => Markdig.Markdown.ToHtml(markdown ?? string.Empty, Pipeline);

    public string ToHtmlDocument(string markdown, bool darkTheme, string? baseUrl = null)
    {
        var body = ToHtmlFragment(markdown);
        var builder = new StringBuilder(body.Length + Styles.Length + 256);

        builder.AppendLine("<!DOCTYPE html>");
        builder.Append("<html lang=\"zh-CN\" data-theme=\"")
            .Append(darkTheme ? "dark" : "light")
            .AppendLine("\">");
        builder.AppendLine("<head>");
        builder.AppendLine("<meta charset=\"utf-8\" />");
        builder.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\" />");

        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            builder.Append("<base href=\"").Append(baseUrl).AppendLine("\" />");
        }

        builder.Append("<style>").Append(Styles).AppendLine("</style>");
        builder.AppendLine("</head>");
        builder.Append("<body>").Append(body).AppendLine("</body>");
        builder.AppendLine("</html>");

        return builder.ToString();
    }

    private const string Styles =
        """
        :root {
          --fg: #1f2328;
          --bg: #ffffff;
          --muted: #59636e;
          --border: #d1d9e0;
          --code-bg: #f6f8fa;
          --accent: #0969da;
          --quote-bar: #d1d9e0;
        }
        html[data-theme="dark"] {
          --fg: #e6edf3;
          --bg: #1b1b1f;
          --muted: #9198a1;
          --border: #3d444d;
          --code-bg: #26262b;
          --accent: #4493f8;
          --quote-bar: #3d444d;
        }
        * { box-sizing: border-box; }
        html, body { margin: 0; padding: 0; }
        body {
          background: var(--bg);
          color: var(--fg);
          font-family: "Segoe UI", "Microsoft YaHei UI", "PingFang SC", sans-serif;
          font-size: 15px;
          line-height: 1.75;
          padding: 20px 26px 48px;
          word-wrap: break-word;
        }
        ::selection { background: rgba(96, 165, 250, .3); }
        h1, h2, h3, h4, h5, h6 { margin: 1.4em 0 .6em; font-weight: 600; line-height: 1.3; }
        h1 { font-size: 1.8em; padding-bottom: .3em; border-bottom: 1px solid var(--border); }
        h2 { font-size: 1.45em; padding-bottom: .3em; border-bottom: 1px solid var(--border); }
        h3 { font-size: 1.2em; }
        h4 { font-size: 1.05em; }
        p { margin: .7em 0; }
        a { color: var(--accent); text-decoration: none; }
        a:hover { text-decoration: underline; }
        ul, ol { padding-left: 1.6em; margin: .6em 0; }
        li { margin: .25em 0; }
        li > input[type="checkbox"] { margin-right: .45em; }
        blockquote {
          margin: .8em 0;
          padding: .2em 1em;
          color: var(--muted);
          border-left: 4px solid var(--quote-bar);
        }
        code {
          font-family: "Cascadia Mono", Consolas, "Courier New", monospace;
          font-size: .88em;
          background: var(--code-bg);
          border-radius: 5px;
          padding: .15em .4em;
        }
        pre {
          background: var(--code-bg);
          border: 1px solid var(--border);
          border-radius: 8px;
          padding: 12px 14px;
          overflow: auto;
        }
        pre code { background: transparent; padding: 0; font-size: .87em; }
        table { border-collapse: collapse; margin: .9em 0; width: 100%; }
        th, td { border: 1px solid var(--border); padding: 6px 12px; }
        th { background: var(--code-bg); font-weight: 600; }
        tr:nth-child(2n) td { background: rgba(127, 127, 127, .06); }
        hr { border: 0; border-top: 1px solid var(--border); margin: 1.6em 0; }
        img { max-width: 100%; border-radius: 6px; }
        .front-matter { color: var(--muted); }
        """;
}
