namespace MarkdownStudio.Core.Text;

public readonly record struct DocumentStats(int Words, int Characters, int Lines, int ReadingMinutes)
{
    /// <summary>Average silent reading speed (words per minute) used for the reading-time estimate.</summary>
    public const int WordsPerMinute = 200;

    public static DocumentStats Empty { get; } = new(0, 0, 1, 0);

    public static DocumentStats Compute(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return Empty;
        }

        int words = 0, characters = 0, lines = 1;
        bool inToken = false, tokenHasContent = false;

        foreach (char c in text)
        {
            if (c == '\n')
            {
                lines++;
            }

            if (char.IsWhiteSpace(c))
            {
                if (inToken && tokenHasContent)
                {
                    words++;
                }

                inToken = false;
                tokenHasContent = false;
                if (c != '\n' && c != '\r')
                {
                    characters++;
                }

                continue;
            }

            characters++;
            inToken = true;
            if (char.IsLetterOrDigit(c))
            {
                tokenHasContent = true; // pure Markdown punctuation such as "-" or "##" is not a word
            }
        }

        if (inToken && tokenHasContent)
        {
            words++;
        }

        int minutes = words == 0 ? 0 : Math.Max(1, (int)Math.Ceiling(words / (double)WordsPerMinute));
        return new DocumentStats(words, characters, lines, minutes);
    }
}
