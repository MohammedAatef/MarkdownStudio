namespace MarkdownStudio.Core.Text;

/// <summary>Allocates the lowest free number for untitled documents.</summary>
public static class UntitledNumber
{
    public static int Next(IEnumerable<int> usedNumbers)
    {
        if (usedNumbers is null)
        {
            throw new ArgumentNullException(nameof(usedNumbers));
        }

        var used = new HashSet<int>(usedNumbers.Where(n => n > 0));
        int n = 1;
        while (used.Contains(n))
        {
            n++;
        }

        return n;
    }
}
