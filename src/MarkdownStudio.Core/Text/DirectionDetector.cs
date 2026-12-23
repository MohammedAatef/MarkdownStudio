namespace MarkdownStudio.Core.Text;

/// <summary>
/// Detects whether Markdown text is predominantly right-to-left (Arabic, Hebrew, Persian, Urdu…)
/// or left-to-right. Markdown syntax, code, link targets and HTML tags are ignored so that
/// an Arabic document full of English code samples is still detected as RTL.
/// </summary>
public static class DirectionDetector
{
    /// <summary>Maximum number of strong letters inspected; enough for a reliable majority.</summary>
    public const int DefaultSampleSize = 4000;

    public static bool IsRtlChar(char c) =>
        (c >= '\u0590' && c <= '\u08FF') ||   // Hebrew, Arabic, Syriac, Thaana, NKo, Samaritan, Arabic Ext-A/B
        (c >= '\uFB1D' && c <= '\uFDFF') ||   // Hebrew + Arabic presentation forms A
        (c >= '\uFE70' && c <= '\uFEFC');     // Arabic presentation forms B (excluding BOM U+FEFF)

    public static bool IsLtrStrongChar(char c) => char.IsLetter(c) && !IsRtlChar(c);

    /// <summary>
    /// Resolves the effective direction: explicit modes are returned unchanged, <see cref="TextDirection.Auto"/>
    /// is detected from <paramref name="text"/>.
    /// </summary>
    public static TextDirection Resolve(TextDirection mode, string? text, TextDirection fallback = TextDirection.LeftToRight) =>
        mode == TextDirection.Auto ? Detect(text, fallback) : mode;

    /// <summary>
    /// Returns <see cref="TextDirection.RightToLeft"/> or <see cref="TextDirection.LeftToRight"/> (never Auto).
    /// </summary>
    public static TextDirection Detect(string? text, TextDirection fallback = TextDirection.LeftToRight, int sampleSize = DefaultSampleSize)
    {
        if (fallback == TextDirection.Auto)
        {
            fallback = TextDirection.LeftToRight;
        }

        if (string.IsNullOrEmpty(text))
        {
            return fallback;
        }

        int rtl = 0, ltr = 0;
        bool inFence = false;
        int i = 0;
        int length = text.Length;

        while (i < length && rtl + ltr < sampleSize)
        {
            // Fenced code blocks are toggled at the start of a line.
            if (i == 0 || text[i - 1] == '\n')
            {
                int lineStart = i;
                while (lineStart < length && (text[lineStart] == ' ' || text[lineStart] == '\t'))
                {
                    lineStart++;
                }

                if (IsFenceAt(text, lineStart))
                {
                    inFence = !inFence;
                    i = SkipToNextLine(text, lineStart);
                    continue;
                }
            }

            if (inFence)
            {
                i = SkipToNextLine(text, i);
                continue;
            }

            char c = text[i];
            switch (c)
            {
                case '`':
                    i = SkipInlineCode(text, i);
                    continue;
                case '<':
                    i = SkipHtmlTag(text, i);
                    continue;
                case ']' when i + 1 < length && text[i + 1] == '(':
                    i = SkipUntil(text, i + 2, ')');
                    continue;
            }

            if (IsRtlChar(c))
            {
                rtl++;
            }
            else if (char.IsLetter(c))
            {
                ltr++;
            }

            i++;
        }

        if (rtl == 0 && ltr == 0)
        {
            return fallback;
        }

        return rtl >= ltr ? TextDirection.RightToLeft : TextDirection.LeftToRight;
    }

    private static bool IsFenceAt(string text, int index) =>
        index + 2 < text.Length &&
        ((text[index] == '`' && text[index + 1] == '`' && text[index + 2] == '`') ||
         (text[index] == '~' && text[index + 1] == '~' && text[index + 2] == '~'));

    private static int SkipToNextLine(string text, int index)
    {
        int newline = text.IndexOf('\n', index);
        return newline < 0 ? text.Length : newline + 1;
    }

    private static int SkipInlineCode(string text, int index)
    {
        int ticks = 0;
        while (index + ticks < text.Length && text[index + ticks] == '`')
        {
            ticks++;
        }

        string closing = new('`', ticks);
        int lineEnd = text.IndexOf('\n', index);
        int close = text.IndexOf(closing, index + ticks, StringComparison.Ordinal);
        if (close < 0 || (lineEnd >= 0 && close > lineEnd))
        {
            return index + ticks; // unmatched backticks are plain text
        }

        return close + ticks;
    }

    private static int SkipHtmlTag(string text, int index)
    {
        int close = text.IndexOf('>', index + 1);
        int lineEnd = text.IndexOf('\n', index);
        if (close < 0 || (lineEnd >= 0 && close > lineEnd))
        {
            return index + 1;
        }

        return close + 1;
    }

    private static int SkipUntil(string text, int index, char terminator)
    {
        int close = text.IndexOf(terminator, index);
        int lineEnd = text.IndexOf('\n', index);
        if (close < 0 || (lineEnd >= 0 && close > lineEnd))
        {
            return index;
        }

        return close + 1;
    }
}
