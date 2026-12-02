using DiffPlex;
using DiffPlex.DiffBuilder;
using DiffPlex.DiffBuilder.Model;

namespace StickyNotes.Application.Diff;

public interface ITextDiffService
{
    SideBySideDiffModel Compare(string leftText, string rightText);
}

public sealed class TextDiffService : ITextDiffService
{
    private readonly ISideBySideDiffBuilder _builder = new SideBySideDiffBuilder(new Differ());

    public SideBySideDiffModel Compare(string leftText, string rightText)
        => _builder.BuildDiffModel(leftText ?? string.Empty, rightText ?? string.Empty);
}
