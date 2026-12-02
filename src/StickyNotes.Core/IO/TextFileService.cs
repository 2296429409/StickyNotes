using System.Text;

namespace StickyNotes.Core.IO;

public sealed record TextFileData(string Text, string EncodingName);

/// <summary>带编码探测的文本文件读写。</summary>
public static class TextFileService
{
    public static async Task<TextFileData> ReadAsync(string path, CancellationToken cancellationToken = default)
    {
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);

        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return new(Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3), FileEncodings.Utf8Bom);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return new(Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2), FileEncodings.Utf16);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
        {
            return new(Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2), FileEncodings.Utf16Be);
        }

        try
        {
            var text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
            return new(text, FileEncodings.Utf8);
        }
        catch (DecoderFallbackException)
        {
            return new(FileEncodings.Get(FileEncodings.Gbk).GetString(bytes), FileEncodings.Gbk);
        }
    }

    public static Task WriteAsync(string path, string text, string? encodingName, CancellationToken cancellationToken = default)
        => File.WriteAllTextAsync(path, text, FileEncodings.Get(encodingName), cancellationToken);
}
