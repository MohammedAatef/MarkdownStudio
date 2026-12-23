namespace MarkdownStudio.Core.Text;

/// <summary>
/// Writing direction of a document. <see cref="Auto"/> means the direction is detected from the content.
/// </summary>
public enum TextDirection
{
    Auto = 0,
    RightToLeft = 1,
    LeftToRight = 2,
}
