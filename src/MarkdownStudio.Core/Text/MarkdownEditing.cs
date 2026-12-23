using System.Text;
using System.Text.RegularExpressions;

namespace MarkdownStudio.Core.Text;

public enum LinePrefixKind
{
    Bullet,
    Numbered,
    Task,
    Quote,
}

/// <summary>
/// Pure Markdown editing operations. Every method returns a <see cref="TextEdit"/> so the UI layer can apply it
/// as a single undoable change without replacing the whole buffer.
/// </summary>
public static class MarkdownEditing
{
    private static readonly Regex BulletRegex = new(@"^(?<indent>[ \t]*)[-*+][ \t]+(?!\[[ xX]\][ \t])", RegexOptions.Compiled);
    private static readonly Regex TaskRegex = new(@"^(?<indent>[ \t]*)[-*+][ \t]+\[[ xX]\][ \t]+", RegexOptions.Compiled);
    private static readonly Regex NumberedRegex = new(@"^(?<indent>[ \t]*)\d+[.)][ \t]+", RegexOptions.Compiled);
    private static readonly Regex QuoteRegex = new(@"^(?<indent>[ \t]*)>[ \t]?", RegexOptions.Compiled);
    private static readonly Regex HeadingRegex = new(@"^(?<indent>[ \t]*)(?<hashes>#{1,6})[ \t]+", RegexOptions.Compiled);
    private static readonly Regex ListItemRegex = new(@"^(?<indent>[ \t]*)(?:(?<bullet>[-*+])|(?<num>\d+)(?<delim>[.)]))(?<space>[ \t]+)(?<task>\[[ xX]\][ \t]+)?", RegexOptions.Compiled);
    private static readonly Regex QuoteContinuationRegex = new(@"^(?<indent>[ \t]*)>[ \t]?", RegexOptions.Compiled);

    /// <summary>Wraps the selection in an inline marker (e.g. <c>**</c>) or removes it when already present.</summary>
    public static TextEdit ToggleWrap(string text, int selectionStart, int selectionLength, string marker, string? placeholder = null)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (string.IsNullOrEmpty(marker))
        {
            throw new ArgumentException("Marker must not be empty.", nameof(marker));
        }

        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);

        int m = marker.Length;
        int selectionEnd = selectionStart + selectionLength;
        string selected = text.Substring(selectionStart, selectionLength);
        char markerChar = marker[0];

        // Case 1: markers sit just outside the selection → remove them.
        int runBefore = CountRun(text, selectionStart - 1, markerChar, -1);
        int runAfter = CountRun(text, selectionEnd, markerChar, +1);
        if (IsRemovableRun(runBefore, runAfter, m))
        {
            return new TextEdit(selectionStart - m, selectionLength + (2 * m), selected, selectionStart - m, selectionLength);
        }

        // Case 2: the selection itself includes the markers → unwrap inside.
        if (selectionLength >= 2 * m)
        {
            int innerBefore = CountRun(selected, 0, markerChar, +1);
            int innerAfter = CountRun(selected, selected.Length - 1, markerChar, -1);
            if (innerBefore < selected.Length && IsRemovableRun(innerBefore, innerAfter, m))
            {
                string inner = selected.Substring(m, selected.Length - (2 * m));
                return new TextEdit(selectionStart, selectionLength, inner, selectionStart, inner.Length);
            }
        }

        // Case 3: wrap. Leading/trailing whitespace stays outside the markers (Markdown requires it).
        int lead = 0;
        while (lead < selected.Length && char.IsWhiteSpace(selected[lead]))
        {
            lead++;
        }

        int trail = 0;
        while (trail < selected.Length - lead && char.IsWhiteSpace(selected[selected.Length - 1 - trail]))
        {
            trail++;
        }

        string core = selected.Substring(lead, selected.Length - lead - trail);
        if (core.Length == 0)
        {
            string body = placeholder ?? string.Empty;
            string inserted = selected + marker + body + marker;
            int caret = selectionStart + selected.Length + m;
            return new TextEdit(selectionStart, selectionLength, inserted, caret, body.Length);
        }

        string replacement = selected[..lead] + marker + core + marker + selected[(selected.Length - trail)..];
        return new TextEdit(selectionStart, selectionLength, replacement, selectionStart + lead + m, core.Length);
    }

    /// <summary>Adds or removes a list/quote prefix on every line touched by the selection.</summary>
    public static TextEdit ToggleLinePrefix(string text, int selectionStart, int selectionLength, LinePrefixKind kind)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);
        (int blockStart, int blockEnd) = GetLineBlock(text, selectionStart, selectionLength);
        string block = text[blockStart..blockEnd];
        string[] lines = block.Split('\n');

        Regex own = kind switch
        {
            LinePrefixKind.Bullet => BulletRegex,
            LinePrefixKind.Numbered => NumberedRegex,
            LinePrefixKind.Task => TaskRegex,
            _ => QuoteRegex,
        };

        bool hasContent = lines.Any(l => !string.IsNullOrWhiteSpace(l));
        bool remove = hasContent && lines.Where(l => !string.IsNullOrWhiteSpace(l)).All(l => own.IsMatch(l));
        int number = 1;

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) && lines.Length > 1)
            {
                continue;
            }

            if (remove)
            {
                Match match = own.Match(line);
                lines[i] = match.Groups["indent"].Value + line[match.Length..];
                continue;
            }

            if (kind != LinePrefixKind.Quote)
            {
                line = StripListPrefix(line);
            }

            string indent = LeadingWhitespace(line);
            string prefix = kind switch
            {
                LinePrefixKind.Bullet => "- ",
                LinePrefixKind.Numbered => $"{number++}. ",
                LinePrefixKind.Task => "- [ ] ",
                _ => "> ",
            };
            lines[i] = indent + prefix + line[indent.Length..];
        }

        return BuildBlockEdit(text, blockStart, block, string.Join('\n', lines), selectionStart, selectionLength, lines.Length);
    }

    /// <summary>Sets (or toggles off) a heading of the given level on every line touched by the selection.</summary>
    public static TextEdit SetHeading(string text, int selectionStart, int selectionLength, int level)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (level is < 1 or > 6)
        {
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);
        (int blockStart, int blockEnd) = GetLineBlock(text, selectionStart, selectionLength);
        string block = text[blockStart..blockEnd];
        string[] lines = block.Split('\n');

        bool hasContent = lines.Any(l => !string.IsNullOrWhiteSpace(l));
        bool remove = hasContent && lines
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .All(l => HeadingRegex.Match(l) is { Success: true } match && match.Groups["hashes"].Length == level);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line) && lines.Length > 1)
            {
                continue;
            }

            Match match = HeadingRegex.Match(line);
            string indent = match.Success ? match.Groups["indent"].Value : LeadingWhitespace(line);
            string content = match.Success ? line[match.Length..] : line[indent.Length..];
            lines[i] = remove ? indent + content : indent + new string('#', level) + " " + content;
        }

        return BuildBlockEdit(text, blockStart, block, string.Join('\n', lines), selectionStart, selectionLength, lines.Length);
    }

    /// <summary>
    /// Inserts a block (code fence, table, rule…) on its own lines, separated from surrounding text by blank lines.
    /// <paramref name="selectOffset"/>/<paramref name="selectLength"/> are relative to <paramref name="block"/>.
    /// </summary>
    public static TextEdit InsertBlock(string text, int selectionStart, int selectionLength, string block, string newline, int selectOffset, int selectLength)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (block is null)
        {
            throw new ArgumentNullException(nameof(block));
        }

        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);
        int selectionEnd = selectionStart + selectionLength;

        string before;
        if (selectionStart == 0)
        {
            before = string.Empty;
        }
        else if (text[selectionStart - 1] == '\n')
        {
            before = PreviousLineIsBlank(text, selectionStart) ? string.Empty : newline;
        }
        else
        {
            before = newline + newline;
        }

        string after;
        if (selectionEnd >= text.Length)
        {
            after = newline;
        }
        else if (text[selectionEnd] == '\n' || text[selectionEnd] == '\r')
        {
            after = newline;
        }
        else
        {
            after = newline + newline;
        }

        string replacement = before + block + after;
        int caret = selectionStart + before.Length + Math.Clamp(selectOffset, 0, block.Length);
        return new TextEdit(selectionStart, selectionLength, replacement, caret, Math.Max(0, selectLength));
    }

    public static TextEdit InsertCodeBlock(string text, int selectionStart, int selectionLength, string newline)
    {
        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);
        string selected = text.Substring(selectionStart, selectionLength).TrimEnd('\r', '\n');
        string block = "```" + newline + selected + newline + "```";
        int caretOffset = selected.Length == 0 ? 3 + newline.Length : 3;
        return InsertBlock(text, selectionStart, selectionLength, block, newline, caretOffset, 0);
    }

    public static TextEdit InsertHorizontalRule(string text, int selectionStart, int selectionLength, string newline) =>
        InsertBlock(text, selectionStart, selectionLength, "---", newline, 3, 0);

    public static TextEdit InsertTable(string text, int selectionStart, int selectionLength, int rows, int columns, string newline, string headerLabel = "عمود")
    {
        string table = BuildTable(rows, columns, newline, headerLabel);
        int firstCell = 2;
        return InsertBlock(text, selectionStart, selectionLength, table, newline, firstCell, $"{headerLabel} 1".Length);
    }

    /// <summary>Builds a pipe table; <paramref name="rows"/> includes the header row.</summary>
    public static string BuildTable(int rows, int columns, string newline, string headerLabel = "عمود")
    {
        rows = Math.Clamp(rows, 2, 64);
        columns = Math.Clamp(columns, 1, 32);
        var sb = new StringBuilder();

        sb.Append('|');
        for (int c = 1; c <= columns; c++)
        {
            sb.Append(' ').Append(headerLabel).Append(' ').Append(c).Append(" |");
        }

        sb.Append(newline).Append('|');
        for (int c = 0; c < columns; c++)
        {
            sb.Append(" --- |");
        }

        for (int r = 1; r < rows; r++)
        {
            sb.Append(newline).Append('|');
            for (int c = 0; c < columns; c++)
            {
                sb.Append("     |");
            }
        }

        return sb.ToString();
    }

    /// <summary>Inserts a Markdown link (or image when <paramref name="image"/> is true) around the selection.</summary>
    public static TextEdit InsertLink(string text, int selectionStart, int selectionLength, bool image, string textPlaceholder, string urlPlaceholder = "https://")
    {
        (selectionStart, selectionLength) = Clamp(text, selectionStart, selectionLength);
        string selected = text.Substring(selectionStart, selectionLength);
        string bang = image ? "!" : string.Empty;

        if (selected.Length == 0)
        {
            string empty = $"{bang}[{textPlaceholder}]({urlPlaceholder})";
            return new TextEdit(selectionStart, 0, empty, selectionStart + bang.Length + 1, textPlaceholder.Length);
        }

        bool looksLikeUrl = Uri.TryCreate(selected.Trim(), UriKind.Absolute, out Uri? uri) &&
                            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        if (looksLikeUrl)
        {
            string fromUrl = $"{bang}[{textPlaceholder}]({selected.Trim()})";
            return new TextEdit(selectionStart, selectionLength, fromUrl, selectionStart + bang.Length + 1, textPlaceholder.Length);
        }

        string link = $"{bang}[{selected}]({urlPlaceholder})";
        int urlStart = selectionStart + bang.Length + selected.Length + 3;
        return new TextEdit(selectionStart, selectionLength, link, urlStart, urlPlaceholder.Length);
    }

    /// <summary>
    /// Called when Enter is pressed: continues a bullet/numbered/task/quote line, or ends the list when the
    /// current item is empty. Returns null when Enter should behave normally.
    /// </summary>
    public static TextEdit? ContinueList(string text, int caret, string newline)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (caret < 0 || caret > text.Length || IsInsideFence(text, caret))
        {
            return null;
        }

        int lineStart = caret == 0 ? 0 : text.LastIndexOf('\n', caret - 1) + 1;
        int lineEnd = text.IndexOf('\n', caret);
        if (lineEnd < 0)
        {
            lineEnd = text.Length;
        }

        string line = text[lineStart..lineEnd].TrimEnd('\r');
        int column = caret - lineStart;

        Match list = ListItemRegex.Match(line);
        Match quote = list.Success ? Match.Empty : QuoteContinuationRegex.Match(line);
        Match prefix = list.Success ? list : quote;
        if (!prefix.Success || column < prefix.Length)
        {
            return null;
        }

        string rest = line[prefix.Length..];
        if (string.IsNullOrWhiteSpace(rest))
        {
            return new TextEdit(lineStart, line.Length, string.Empty, lineStart, 0);
        }

        string indent = prefix.Groups["indent"].Value;
        string next;
        if (list.Success)
        {
            string marker = list.Groups["num"].Success
                ? (int.TryParse(list.Groups["num"].Value, out int n) ? n + 1 : 1) + list.Groups["delim"].Value
                : list.Groups["bullet"].Value;
            next = indent + marker + list.Groups["space"].Value + (list.Groups["task"].Success ? "[ ] " : string.Empty);
        }
        else
        {
            next = indent + "> ";
        }

        string insert = newline + next;
        return new TextEdit(caret, 0, insert, caret + insert.Length, 0);
    }

    /// <summary>True when <paramref name="position"/> lies inside a fenced code block.</summary>
    public static bool IsInsideFence(string text, int position)
    {
        bool inside = false;
        int lineStart = 0;
        while (lineStart < position && lineStart < text.Length)
        {
            int lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = text.Length;
            }

            if (lineEnd >= position)
            {
                break;
            }

            ReadOnlySpan<char> trimmed = text.AsSpan(lineStart, lineEnd - lineStart).TrimStart();
            if (trimmed.StartsWith("```".AsSpan(), StringComparison.Ordinal) ||
                trimmed.StartsWith("~~~".AsSpan(), StringComparison.Ordinal))
            {
                inside = !inside;
            }

            lineStart = lineEnd + 1;
        }

        return inside;
    }

    private static TextEdit BuildBlockEdit(string text, int blockStart, string oldBlock, string newBlock, int selectionStart, int selectionLength, int lineCount)
    {
        if (selectionLength == 0 && lineCount == 1)
        {
            int caret = Math.Clamp(selectionStart + (newBlock.Length - oldBlock.Length), blockStart, blockStart + newBlock.Length);
            return new TextEdit(blockStart, oldBlock.Length, newBlock, caret, 0);
        }

        int length = newBlock.EndsWith('\r') ? newBlock.Length - 1 : newBlock.Length;
        return new TextEdit(blockStart, oldBlock.Length, newBlock, blockStart, length);
    }

    private static string StripListPrefix(string line)
    {
        foreach (Regex regex in new[] { TaskRegex, BulletRegex, NumberedRegex })
        {
            Match match = regex.Match(line);
            if (match.Success)
            {
                return match.Groups["indent"].Value + line[match.Length..];
            }
        }

        return line;
    }

    private static string LeadingWhitespace(string line)
    {
        int i = 0;
        while (i < line.Length && (line[i] == ' ' || line[i] == '\t'))
        {
            i++;
        }

        return line[..i];
    }

    private static (int Start, int End) GetLineBlock(string text, int selectionStart, int selectionLength)
    {
        int start = selectionStart == 0 ? 0 : text.LastIndexOf('\n', selectionStart - 1) + 1;
        int selectionEnd = selectionStart + selectionLength;
        if (selectionLength > 0 && text[selectionEnd - 1] == '\n')
        {
            selectionEnd--;
        }

        int end = text.IndexOf('\n', selectionEnd);
        if (end < 0)
        {
            end = text.Length;
        }

        return (start, Math.Max(start, end));
    }

    private static bool PreviousLineIsBlank(string text, int lineStart)
    {
        int prevEnd = lineStart - 1;
        int prevStart = prevEnd == 0 ? 0 : text.LastIndexOf('\n', prevEnd - 1) + 1;
        return text.AsSpan(prevStart, prevEnd - prevStart).IsWhiteSpace();
    }

    private static int CountRun(string text, int index, char c, int step)
    {
        int count = 0;
        while (index >= 0 && index < text.Length && text[index] == c && count < 4)
        {
            count++;
            index += step;
        }

        return count;
    }

    private static bool IsRemovableRun(int before, int after, int markerLength) =>
        before == after && before >= markerLength && (before == markerLength || before == 3);

    private static (int Start, int Length) Clamp(string text, int start, int length)
    {
        start = Math.Clamp(start, 0, text.Length);
        length = Math.Clamp(length, 0, text.Length - start);
        return (start, length);
    }
}
