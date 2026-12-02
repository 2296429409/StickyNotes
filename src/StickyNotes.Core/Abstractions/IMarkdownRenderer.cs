namespace StickyNotes.Core.Abstractions;

public interface IMarkdownRenderer
{
    /// <summary>把 Markdown 渲染为可直接喂给 WebView2 的完整 HTML 文档。</summary>
    /// <param name="baseUrl">用于解析 attachments/ 相对图片的基准地址。</param>
    string ToHtmlDocument(string markdown, bool darkTheme, string? baseUrl = null);

    /// <summary>把 Markdown 渲染为 HTML 片段（用于导出/打印）。</summary>
    string ToHtmlFragment(string markdown);
}
