namespace MarkdownStudio.Core.Text;

/// <summary>
/// A single, undoable replacement in a text buffer plus the selection to apply afterwards.
/// <para><see cref="Start"/>/<see cref="Length"/> are positions in the original text,
/// <see cref="SelectionStart"/>/<see cref="SelectionLength"/> are positions in the resulting text.</para>
/// </summary>
public sealed record TextEdit(int Start, int Length, string Replacement, int SelectionStart, int SelectionLength)
{
    public string ApplyTo(string text)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        return string.Concat(text.AsSpan(0, Start), Replacement, text.AsSpan(Start + Length));
    }
}
