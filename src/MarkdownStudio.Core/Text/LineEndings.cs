namespace MarkdownStudio.Core.Text;

public static class LineEndings
{
    public const string CrLf = "\r\n";
    public const string Lf = "\n";

    /// <summary>Returns the line ending used by the first line break, or CRLF when the text has none.</summary>
    public static string Detect(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return CrLf;
        }

        int index = text.IndexOf('\n');
        if (index < 0)
        {
            return CrLf;
        }

        return index > 0 && text[index - 1] == '\r' ? CrLf : Lf;
    }

    /// <summary>Converts every CRLF, CR or LF in <paramref name="text"/> to <paramref name="newline"/>.</summary>
    public static string Normalize(string? text, string newline)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        string lf = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        return newline == Lf ? lf : lf.Replace("\n", newline, StringComparison.Ordinal);
    }

    public static string DisplayName(string newline) => newline == Lf ? "LF" : "CRLF";
}
