namespace StickyNotes.Core.Entities;

/// <summary>
/// 一条便签的领域模型。
/// </summary>
public sealed class Note
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Title { get; set; } = "未命名便签";

    /// <summary>Markdown 正文。</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>关联的本地文件路径；为空表示仅存于数据库。</summary>
    public string? FilePath { get; set; }

    /// <summary>关联文件读入时使用的编码（webName 风格，如 utf-8、gbk）。</summary>
    public string? FileEncoding { get; set; } = "utf-8";

    public bool IsPinned { get; set; }

    /// <summary>列表中的手动排序位；越小越靠前。</summary>
    public int SortOrder { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.Now;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.Now;

    public Note Clone() => new()
    {
        Id = Id,
        Title = Title,
        Content = Content,
        FilePath = FilePath,
        FileEncoding = FileEncoding,
        IsPinned = IsPinned,
        SortOrder = SortOrder,
        CreatedAt = CreatedAt,
        UpdatedAt = UpdatedAt
    };
}
