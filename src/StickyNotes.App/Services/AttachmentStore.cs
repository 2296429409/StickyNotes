using System.IO;
using System.Windows.Media.Imaging;
using StickyNotes.Infrastructure.Storage;

namespace StickyNotes.App.Services;

/// <summary>截图与粘贴图片统一落在 attachments 目录，Markdown 里写相对路径。</summary>
public static class AttachmentStore
{
    public static string DirectoryPath => Path.Combine(AppPaths.Root, "attachments");

    public static string SaveBitmap(BitmapSource source, string prefix)
    {
        Directory.CreateDirectory(DirectoryPath);

        var fileName = $"{prefix}-{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid().ToString("N")[..6]}.png";
        var fullPath = Path.Combine(DirectoryPath, fileName);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));

        using (var stream = File.Create(fullPath))
        {
            encoder.Save(stream);
        }

        // Markdown 中使用相对路径，预览通过虚拟主机映射解析
        return "attachments/" + fileName;
    }
}
