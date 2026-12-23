using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Tests;

public class MarkdownEditingTests
{
    private const string Nl = "\r\n";

    private static (string Text, string Selected) Apply(string text, TextEdit edit)
    {
        string result = edit.ApplyTo(text);
        return (result, result.Substring(edit.SelectionStart, edit.SelectionLength));
    }

    [Fact]
    public void ToggleWrap_WrapsSelection()
    {
        var (text, selected) = Apply("قل مرحبا الآن", MarkdownEditing.ToggleWrap("قل مرحبا الآن", 3, 5, "**"));
        Assert.Equal("قل **مرحبا** الآن", text);
        Assert.Equal("مرحبا", selected);
    }

    [Fact]
    public void ToggleWrap_UnwrapsWhenMarkersAroundSelection()
    {
        const string source = "قل **مرحبا** الآن";
        var (text, selected) = Apply(source, MarkdownEditing.ToggleWrap(source, 5, 5, "**"));
        Assert.Equal("قل مرحبا الآن", text);
        Assert.Equal("مرحبا", selected);
    }

    [Fact]
    public void ToggleWrap_UnwrapsWhenSelectionIncludesMarkers()
    {
        const string source = "a **bold** b";
        var (text, selected) = Apply(source, MarkdownEditing.ToggleWrap(source, 2, 8, "**"));
        Assert.Equal("a bold b", text);
        Assert.Equal("bold", selected);
    }

    [Fact]
    public void ToggleWrap_ItalicInsideBold_WrapsInsteadOfBreakingBold()
    {
        const string source = "**word**";
        var (text, _) = Apply(source, MarkdownEditing.ToggleWrap(source, 2, 4, "*"));
        Assert.Equal("***word***", text);

        var (back, _) = Apply(text, MarkdownEditing.ToggleWrap(text, 3, 4, "*"));
        Assert.Equal("**word**", back);
    }

    [Fact]
    public void ToggleWrap_KeepsSurroundingWhitespaceOutside()
    {
        var (text, selected) = Apply("x word y", MarkdownEditing.ToggleWrap("x word y", 1, 6, "~~"));
        Assert.Equal("x ~~word~~ y", text);
        Assert.Equal("word", selected);
    }

    [Fact]
    public void ToggleWrap_EmptySelection_InsertsPlaceholder()
    {
        var (text, selected) = Apply("ab", MarkdownEditing.ToggleWrap("ab", 1, 0, "**", "نص"));
        Assert.Equal("a**نص**b", text);
        Assert.Equal("نص", selected);
    }

    [Fact]
    public void ToggleLinePrefix_AddsBulletsToEveryLine()
    {
        const string source = "أول\r\nثاني\r\nثالث";
        var (text, _) = Apply(source, MarkdownEditing.ToggleLinePrefix(source, 0, source.Length, LinePrefixKind.Bullet));
        Assert.Equal("- أول\r\n- ثاني\r\n- ثالث", text);

        var (removed, _) = Apply(text, MarkdownEditing.ToggleLinePrefix(text, 0, text.Length, LinePrefixKind.Bullet));
        Assert.Equal(source, removed);
    }

    [Fact]
    public void ToggleLinePrefix_NumbersLinesAndConvertsFromBullets()
    {
        const string source = "- a\r\n- b";
        var (text, _) = Apply(source, MarkdownEditing.ToggleLinePrefix(source, 0, source.Length, LinePrefixKind.Numbered));
        Assert.Equal("1. a\r\n2. b", text);
    }

    [Fact]
    public void ToggleLinePrefix_TaskOnCurrentLine_MovesCaret()
    {
        const string source = "first\r\nمهمة";
        int caret = source.Length;
        TextEdit edit = MarkdownEditing.ToggleLinePrefix(source, caret, 0, LinePrefixKind.Task);
        string text = edit.ApplyTo(source);
        Assert.Equal("first\r\n- [ ] مهمة", text);
        Assert.Equal(text.Length, edit.SelectionStart);
    }

    [Fact]
    public void ToggleLinePrefix_SkipsBlankLinesInMultiLineSelection()
    {
        const string source = "a\r\n\r\nb";
        var (text, _) = Apply(source, MarkdownEditing.ToggleLinePrefix(source, 0, source.Length, LinePrefixKind.Quote));
        Assert.Equal("> a\r\n\r\n> b", text);
    }

    [Fact]
    public void SetHeading_ReplacesAndToggles()
    {
        const string source = "## عنوان";
        var (h1, _) = Apply(source, MarkdownEditing.SetHeading(source, 3, 0, 1));
        Assert.Equal("# عنوان", h1);

        var (none, _) = Apply(h1, MarkdownEditing.SetHeading(h1, 2, 0, 1));
        Assert.Equal("عنوان", none);
    }

    [Fact]
    public void InsertTable_IsSeparatedByBlankLinesAndSelectsFirstHeader()
    {
        const string source = "نص";
        TextEdit edit = MarkdownEditing.InsertTable(source, source.Length, 0, 3, 2, Nl);
        string text = edit.ApplyTo(source);
        Assert.Equal("نص\r\n\r\n| عمود 1 | عمود 2 |\r\n| --- | --- |\r\n|     |     |\r\n|     |     |\r\n", text);
        Assert.Equal("عمود 1", text.Substring(edit.SelectionStart, edit.SelectionLength));
    }

    [Fact]
    public void InsertCodeBlock_WrapsSelection()
    {
        const string source = "var x = 1;";
        TextEdit edit = MarkdownEditing.InsertCodeBlock(source, 0, source.Length, Nl);
        Assert.Equal("```\r\nvar x = 1;\r\n```\r\n", edit.ApplyTo(source));
        Assert.Equal(3, edit.SelectionStart); // language slot
    }

    [Fact]
    public void InsertLink_UsesSelectionAsText()
    {
        var (text, selected) = Apply("موقع", MarkdownEditing.InsertLink("موقع", 0, 4, image: false, "نص"));
        Assert.Equal("[موقع](https://)", text);
        Assert.Equal("https://", selected);
    }

    [Fact]
    public void InsertLink_UsesSelectedUrlAsTarget()
    {
        const string url = "https://github.com";
        var (text, selected) = Apply(url, MarkdownEditing.InsertLink(url, 0, url.Length, image: true, "وصف"));
        Assert.Equal("![وصف](https://github.com)", text);
        Assert.Equal("وصف", selected);
    }

    [Theory]
    [InlineData("- عنصر", "- عنصر\r\n- ")]
    [InlineData("  * item", "  * item\r\n  * ")]
    [InlineData("3. ثالث", "3. ثالث\r\n4. ")]
    [InlineData("- [x] تم", "- [x] تم\r\n- [ ] ")]
    [InlineData("> اقتباس", "> اقتباس\r\n> ")]
    public void ContinueList_ContinuesMarkers(string source, string expected)
    {
        TextEdit? edit = MarkdownEditing.ContinueList(source, source.Length, Nl);
        Assert.NotNull(edit);
        Assert.Equal(expected, edit.ApplyTo(source));
        Assert.Equal(expected.Length, edit.SelectionStart);
    }

    [Fact]
    public void ContinueList_EmptyItemEndsList()
    {
        const string source = "- a\r\n- ";
        TextEdit? edit = MarkdownEditing.ContinueList(source, source.Length, Nl);
        Assert.NotNull(edit);
        Assert.Equal("- a\r\n", edit.ApplyTo(source));
    }

    [Theory]
    [InlineData("plain text")]
    [InlineData("```\r\n- inside code")]
    public void ContinueList_ReturnsNullOutsideLists(string source) =>
        Assert.Null(MarkdownEditing.ContinueList(source, source.Length, Nl));

    [Fact]
    public void ContinueList_CaretInsideMarker_ReturnsNull() =>
        Assert.Null(MarkdownEditing.ContinueList("- item", 1, Nl));
}
