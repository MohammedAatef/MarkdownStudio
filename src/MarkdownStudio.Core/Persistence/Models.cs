using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Persistence;

public enum ViewMode
{
    Editor,
    Split,
    Preview,
}

public sealed class AppSettings
{
    public bool IsDarkTheme { get; set; }

    public ViewMode ViewMode { get; set; } = ViewMode.Split;

    public bool SyncScroll { get; set; } = true;

    public bool WordWrap { get; set; } = true;

    public double EditorFontSize { get; set; } = 15;

    public TextDirection DefaultDirection { get; set; } = TextDirection.Auto;

    /// <summary>Editor share of the split view (0.15 – 0.85).</summary>
    public double SplitRatio { get; set; } = 0.5;

    public WindowPlacement Window { get; set; } = new();
}

public sealed class WindowPlacement
{
    public double? Left { get; set; }

    public double? Top { get; set; }

    public double Width { get; set; } = 1280;

    public double Height { get; set; } = 800;

    public bool IsMaximized { get; set; }
}

public sealed class SessionState
{
    public List<SessionDocument> Documents { get; set; } = [];

    public int ActiveIndex { get; set; }
}

public sealed class SessionDocument
{
    public string? FilePath { get; set; }

    /// <summary>Unsaved buffer content; null when the document matches the file on disk.</summary>
    public string? UnsavedText { get; set; }

    public int UntitledNumber { get; set; }

    public TextDirection Direction { get; set; } = TextDirection.Auto;

    public string LineEnding { get; set; } = LineEndings.CrLf;

    public int CodePage { get; set; } = 65001;

    public bool HasBom { get; set; }

    public int CaretIndex { get; set; }
}
