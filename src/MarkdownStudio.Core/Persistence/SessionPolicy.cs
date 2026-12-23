namespace MarkdownStudio.Core.Persistence;

/// <summary>Pure rules for building and reading the saved session.</summary>
public static class SessionPolicy
{
    public static int NormalizeActiveIndex(int index, int documentCount) =>
        documentCount <= 0 ? 0 : Math.Clamp(index, 0, documentCount - 1);

    public static SessionState Create(IReadOnlyList<SessionDocument> documents, int activeIndex)
    {
        if (documents is null)
        {
            throw new ArgumentNullException(nameof(documents));
        }

        return new SessionState
        {
            Documents = documents.ToList(),
            ActiveIndex = NormalizeActiveIndex(activeIndex, documents.Count),
        };
    }
}
