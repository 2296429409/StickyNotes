using StickyNotes.Core.Abstractions;
using StickyNotes.Core.Entities;
using StickyNotes.Core.IO;

namespace StickyNotes.Application.Notes;

/// <summary>便签用例：加载、创建、打开本地文件、保存、删除。</summary>
public sealed class NoteService(INoteStore store)
{
    public Task<IReadOnlyList<Note>> LoadAllAsync(CancellationToken cancellationToken = default)
        => store.GetAllAsync(cancellationToken);

    public Note Create(string? content = null)
    {
        var text = content ?? string.Empty;
        return new Note
        {
            Title = SuggestTitle(text),
            Content = text,
            FileEncoding = FileEncodings.Utf8,
            CreatedAt = DateTimeOffset.Now,
            UpdatedAt = DateTimeOffset.Now
        };
    }

    /// <summary>读取磁盘上的文本文件，生成一条关联该文件的便签。</summary>
    public async Task<Note> OpenFileAsync(string path, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);
        var data = await TextFileService.ReadAsync(fullPath, cancellationToken).ConfigureAwait(false);

        return new Note
        {
            Title = SuggestTitle(data.Text),
            Content = data.Text,
            FilePath = fullPath,
            FileEncoding = data.EncodingName,
            CreatedAt = DateTimeOffset.Now,
            UpdatedAt = DateTimeOffset.Now
        };
    }

    /// <summary>保存便签：有关联文件时按原编码回写磁盘，再更新数据库。</summary>
    public async Task SaveAsync(Note note, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(note.Title))
        {
            note.Title = SuggestTitle(note.Content);
        }

        note.UpdatedAt = DateTimeOffset.Now;

        if (!string.IsNullOrWhiteSpace(note.FilePath))
        {
            await TextFileService
                .WriteAsync(note.FilePath, note.Content, note.FileEncoding, cancellationToken)
                .ConfigureAwait(false);
        }

        await store.UpsertAsync(note, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>另存为指定路径，并让便签跟随该文件。</summary>
    public async Task SaveAsAsync(Note note, string path, CancellationToken cancellationToken = default)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await TextFileService
            .WriteAsync(fullPath, note.Content, note.FileEncoding, cancellationToken)
            .ConfigureAwait(false);

        note.FilePath = fullPath;
        note.UpdatedAt = DateTimeOffset.Now;
        await store.UpsertAsync(note, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>只更新排序位，不触碰磁盘文件。</summary>
    public Task UpdateOrderAsync(Note note, int order, CancellationToken cancellationToken = default)
    {
        note.SortOrder = order;
        return store.UpsertAsync(note, cancellationToken);
    }

    public Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
        => store.DeleteAsync(id, cancellationToken);

    /// <summary>取正文第一行有效文字作为标题。</summary>
    public static string SuggestTitle(string content)
    {
        foreach (var raw in content.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0)
            {
                continue;
            }

            line = line.TrimStart('#', '>', '-', '*', '+', ' ', '\t').Trim();
            if (line.Length == 0)
            {
                continue;
            }

            return line.Length <= 40 ? line : line[..40];
        }

        return "未命名便签";
    }
}
