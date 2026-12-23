using System.Text.RegularExpressions;

namespace MarkdownStudio.Core.Text;

/// <summary>
/// Toggles the n-th GitHub task list checkbox (<c>- [ ]</c> / <c>- [x]</c>) in Markdown source.
/// The index matches the order in which the rendered preview shows task checkboxes.
/// </summary>
public static class TaskListToggler
{
    private static readonly Regex TaskLineRegex = new(
        @"^[ \t]*(?:>[ \t]?)*[ \t]*(?:[-*+]|\d+[.)])[ \t]+\[(?<state>[ xX])\](?=[ \t\r]|$)",
        RegexOptions.Compiled);

    public static TextEdit? Toggle(string text, int taskIndex)
    {
        if (text is null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        if (taskIndex < 0)
        {
            return null;
        }

        int current = 0;
        bool inFence = false;
        int lineStart = 0;

        while (lineStart <= text.Length)
        {
            int lineEnd = text.IndexOf('\n', lineStart);
            if (lineEnd < 0)
            {
                lineEnd = text.Length;
            }

            string line = text[lineStart..lineEnd];
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
            {
                inFence = !inFence;
            }
            else if (!inFence)
            {
                Match match = TaskLineRegex.Match(line);
                if (match.Success)
                {
                    if (current == taskIndex)
                    {
                        Group state = match.Groups["state"];
                        string replacement = state.Value == " " ? "x" : " ";
                        int position = lineStart + state.Index;
                        return new TextEdit(position, 1, replacement, position + 1, 0);
                    }

                    current++;
                }
            }

            if (lineEnd == text.Length)
            {
                break;
            }

            lineStart = lineEnd + 1;
        }

        return null;
    }
}
