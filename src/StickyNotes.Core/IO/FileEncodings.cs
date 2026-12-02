using System.Text;

namespace StickyNotes.Core.IO;

/// <summary>本地文件编码的名称映射。</summary>
public static class FileEncodings
{
    public const string Utf8 = "utf-8";
    public const string Utf8Bom = "utf-8-bom";
    public const string Utf16 = "utf-16";
    public const string Utf16Be = "utf-16BE";
    public const string Gbk = "gbk";

    static FileEncodings()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static Encoding Get(string? name) => name switch
    {
        Utf8Bom => new UTF8Encoding(true),
        Utf16 => Encoding.Unicode,
        Utf16Be => Encoding.BigEndianUnicode,
        Gbk => Encoding.GetEncoding(936),
        _ => new UTF8Encoding(false)
    };

    public static string DisplayName(string? name) => name switch
    {
        Utf8Bom => "UTF-8 BOM",
        Utf16 => "UTF-16 LE",
        Utf16Be => "UTF-16 BE",
        Gbk => "GBK",
        _ => "UTF-8"
    };
}
