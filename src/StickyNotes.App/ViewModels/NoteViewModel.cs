using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using StickyNotes.Application.Notes;
using StickyNotes.Core.Entities;
using StickyNotes.Core.IO;

namespace StickyNotes.App.ViewModels;

/// <summary>单条便签的界面模型，包住领域实体。</summary>
public partial class NoteViewModel : ObservableObject
{
    private readonly Note _model;

    [ObservableProperty] private string _title;
    [ObservableProperty] private string _content;
    [ObservableProperty] private bool _isPinned;
    [ObservableProperty] private DateTimeOffset _updatedAt;
    [ObservableProperty] private bool _isDirty;

    public NoteViewModel(Note model)
    {
        _model = model;
        _title = model.Title;
        _content = model.Content;
        _isPinned = model.IsPinned;
        _updatedAt = model.UpdatedAt;
    }

    public Guid Id => _model.Id;

    /// <summary>关联的本地文件；为空表示纯数据库便签。</summary>
    public string? FilePath => _model.FilePath;

    public string FileBadge => string.IsNullOrEmpty(FilePath) ? string.Empty : Path.GetFileName(FilePath);

    /// <summary>左侧列表只显示一行：有文件显示文件名，否则显示标题。</summary>
    public string ListTitle => string.IsNullOrEmpty(FilePath) ? Title : Path.GetFileName(FilePath);

    public bool HasFile => !string.IsNullOrEmpty(FilePath);

    public string EncodingName => _model.FileEncoding ?? FileEncodings.Utf8;

    public string EncodingLabel => FileEncodings.DisplayName(_model.FileEncoding);

    public string Summary
    {
        get
        {
            var text = Content.Replace('\r', ' ').Replace('\n', ' ').Trim();
            if (text.Length == 0)
            {
                return "空便签";
            }

            return text.Length <= 60 ? text : string.Concat(text.AsSpan(0, 60), "…");
        }
    }

    public string UpdatedAtText => UpdatedAt.ToLocalTime().ToString("MM-dd HH:mm");

    public Note ToModel()
    {
        _model.Title = Title;
        _model.Content = Content;
        _model.IsPinned = IsPinned;
        _model.UpdatedAt = UpdatedAt;
        return _model;
    }

    public int SortOrder
    {
        get => _model.SortOrder;
        set => _model.SortOrder = value;
    }

    public void AttachFile(string? path)
    {
        _model.FilePath = path;
        OnPropertyChanged(nameof(FilePath));
        OnPropertyChanged(nameof(FileBadge));
        OnPropertyChanged(nameof(HasFile));
    }

    partial void OnContentChanged(string value)
    {
        IsDirty = true;
        Title = NoteService.SuggestTitle(value);
        OnPropertyChanged(nameof(Summary));
    }

    partial void OnUpdatedAtChanged(DateTimeOffset value) => OnPropertyChanged(nameof(UpdatedAtText));
}
