namespace MarkdownStudio.Core.Text;

public static class TextSearch
{
    private static StringComparison Comparison(bool matchCase) =>
        matchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;

    /// <summary>Finds the next occurrence at or after <paramref name="startIndex"/>, wrapping to the top. Returns -1 when absent.</summary>
    public static int FindNext(string text, string query, int startIndex, bool matchCase, bool wrap = true)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return -1;
        }

        startIndex = Math.Clamp(startIndex, 0, text.Length);
        int index = text.IndexOf(query, startIndex, Comparison(matchCase));
        if (index < 0 && wrap && startIndex > 0)
        {
            index = text.IndexOf(query, 0, Comparison(matchCase));
        }

        return index;
    }

    /// <summary>Finds the last occurrence that starts before <paramref name="beforeIndex"/>, wrapping to the bottom.</summary>
    public static int FindPrevious(string text, string query, int beforeIndex, bool matchCase, bool wrap = true)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return -1;
        }

        beforeIndex = Math.Clamp(beforeIndex, 0, text.Length);
        int index = -1;
        if (beforeIndex > 0)
        {
            int searchEnd = Math.Min(text.Length, beforeIndex - 1 + query.Length);
            index = text[..searchEnd].LastIndexOf(query, Comparison(matchCase));
            if (index >= beforeIndex)
            {
                index = -1;
            }
        }

        if (index < 0 && wrap)
        {
            index = text.LastIndexOf(query, Comparison(matchCase));
        }

        return index;
    }

    public static int CountMatches(string text, string query, bool matchCase)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return 0;
        }

        int count = 0, index = 0;
        while ((index = text.IndexOf(query, index, Comparison(matchCase))) >= 0)
        {
            count++;
            index += query.Length;
        }

        return count;
    }

    public static (string Text, int Count) ReplaceAll(string text, string query, string replacement, bool matchCase)
    {
        int count = CountMatches(text, query, matchCase);
        if (count == 0)
        {
            return (text, 0);
        }

        return (text.Replace(query, replacement ?? string.Empty, Comparison(matchCase)), count);
    }

    public static bool IsMatch(string candidate, string query, bool matchCase) =>
        !string.IsNullOrEmpty(query) && string.Equals(candidate, query, Comparison(matchCase));
}
