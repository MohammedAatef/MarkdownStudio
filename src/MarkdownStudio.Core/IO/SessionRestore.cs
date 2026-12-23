using System.Text;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.IO;

/// <summary>Editor state needed to recreate a tab from the saved session.</summary>
public sealed record RestoredDocument(
    string Text,
    string? FilePath,
    int UntitledNumber,
    TextDirection Direction,
    string LineEnding,
    Encoding Encoding,
    bool IsDirty);

/// <summary>Resolves a <see cref="SessionDocument"/> into editor state without depending on WPF.</summary>
public static class SessionRestore
{
    public static async Task<RestoredDocument?> LoadAsync(
        SessionDocument item,
        Func<int>? nextUntitledNumber = null,
        CancellationToken cancellationToken = default)
    {
        if (item is null)
        {
            throw new ArgumentNullException(nameof(item));
        }

        if (!string.IsNullOrWhiteSpace(item.FilePath) && File.Exists(item.FilePath))
        {
            MarkdownFileContent loaded = await MarkdownFile.LoadAsync(item.FilePath, cancellationToken);
            string text = item.UnsavedText is not null
                ? LineEndings.Normalize(item.UnsavedText, LineEndings.CrLf)
                : loaded.Text;

            return new RestoredDocument(
                text,
                item.FilePath,
                0,
                item.Direction,
                loaded.LineEnding,
                loaded.Encoding,
                IsDirty: item.UnsavedText is not null);
        }

        if (!string.IsNullOrEmpty(item.UnsavedText))
        {
            int untitledNumber = item.UntitledNumber > 0 ? item.UntitledNumber : nextUntitledNumber?.Invoke() ?? 1;
            return new RestoredDocument(
                LineEndings.Normalize(item.UnsavedText, LineEndings.CrLf),
                null,
                untitledNumber,
                item.Direction,
                item.LineEnding,
                MarkdownFile.FromStoredName(item.CodePage, item.HasBom),
                IsDirty: true);
        }

        return null;
    }
}
