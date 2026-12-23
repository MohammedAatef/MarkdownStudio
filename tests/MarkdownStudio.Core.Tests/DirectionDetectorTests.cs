using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Tests;

public class DirectionDetectorTests
{
    [Theory]
    [InlineData("# مرحبا بالعالم\n\nهذا نص عربي.", TextDirection.RightToLeft)]
    [InlineData("# Hello world\n\nThis is English.", TextDirection.LeftToRight)]
    [InlineData("שלום עולם", TextDirection.RightToLeft)]
    [InlineData("سلام دنیا، این یک متن فارسی است", TextDirection.RightToLeft)]
    public void Detect_ReturnsDominantDirection(string text, TextDirection expected) =>
        Assert.Equal(expected, DirectionDetector.Detect(text));

    [Fact]
    public void Detect_IgnoresCodeBlocksLinksAndHtml()
    {
        const string text = """
            # دليل الاستخدام

            ```csharp
            public static void Main(string[] args) { Console.WriteLine("Hello World from a long English code sample"); }
            ```

            اضغط [هنا](https://example.com/some/very/long/english/path/to/documentation) و `someVeryLongEnglishIdentifier` <div class="container-fluid-wrapper">
            """;

        Assert.Equal(TextDirection.RightToLeft, DirectionDetector.Detect(text));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345 --- *** !!!")]
    public void Detect_UsesFallbackWhenNoLetters(string? text)
    {
        Assert.Equal(TextDirection.RightToLeft, DirectionDetector.Detect(text, TextDirection.RightToLeft));
        Assert.Equal(TextDirection.LeftToRight, DirectionDetector.Detect(text, TextDirection.Auto));
    }

    [Fact]
    public void Resolve_KeepsExplicitDirection()
    {
        Assert.Equal(TextDirection.LeftToRight, DirectionDetector.Resolve(TextDirection.LeftToRight, "نص عربي"));
        Assert.Equal(TextDirection.RightToLeft, DirectionDetector.Resolve(TextDirection.Auto, "نص عربي"));
    }

    [Theory]
    [InlineData('ع', true)]
    [InlineData('א', true)]
    [InlineData('ﻻ', true)]
    [InlineData('A', false)]
    [InlineData('\uFEFF', false)]
    public void IsRtlChar_ClassifiesCorrectly(char c, bool expected) =>
        Assert.Equal(expected, DirectionDetector.IsRtlChar(c));
}
