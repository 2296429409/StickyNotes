using StickyNotes.Core.Entities;

namespace StickyNotes.Core.Abstractions;

public interface INoteStore
{
    Task<IReadOnlyList<Note>> GetAllAsync(CancellationToken cancellationToken = default);

    Task UpsertAsync(Note note, CancellationToken cancellationToken = default);

    Task DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
