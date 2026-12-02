namespace StickyNotes.Core.Abstractions;

public interface IWordExporter
{
    /// <summary>把 Markdown 导出为带自动目录的 Word 文档。</summary>
    /// <param name="markdown">正文。</param>
    /// <param name="outputPath">docx 输出路径。</param>
    /// <param name="title">文档标题，作为封面标题。</param>
    /// <param name="imageBaseDirectory">解析 <c>attachments/xxx.png</c> 这类相对图片的根目录。</param>
    Task ExportAsync(
        string markdown,
        string outputPath,
        string title,
        string imageBaseDirectory,
        CancellationToken cancellationToken = default);
}
