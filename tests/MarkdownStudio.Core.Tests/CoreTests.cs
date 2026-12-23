using System.Text;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Rendering;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Tests;

public class TextSearchTests
{
    [Fact]
    public void FindNext_WrapsAround()
    {
        const string text = "مرحبا يا عالم، مرحبا";
        Assert.Equal(15, TextSearch.FindNext(text, "مرحبا", 1, matchCase: true));
        Assert.Equal(0, TextSearch.FindNext(text, "مرحبا", 16, matchCase: true));
    }

    [Fact]
    public void FindNext_RespectsCase()
    {
        Assert.Equal(-1, TextSearch.FindNext("Hello", "hello", 0, matchCase: true));
        Assert.Equal(0, TextSearch.FindNext("Hello", "hello", 0, matchCase: false));
    }

    [Fact]
    public void FindPrevious_FindsMatchBeforeIndexAndWraps()
    {
        const string text = "ab ab ab";
        Assert.Equal(3, TextSearch.FindPrevious(text, "ab", 6, matchCase: true));
        Assert.Equal(6, TextSearch.FindPrevious(text, "ab", 0, matchCase: true));
    }

    [Fact]
    public void ReplaceAll_ReturnsCount()
    {
        var (text, count) = TextSearch.ReplaceAll("قط قط كلب", "قط", "أسد", matchCase: true);
        Assert.Equal("أسد أسد كلب", text);
        Assert.Equal(2, count);
    }
}

public class TaskListTogglerTests
{
    [Fact]
    public void Toggle_FlipsNthTaskAndSkipsCodeFences()
    {
        const string text = "- [ ] أول\n```\n- [ ] ليس مهمة\n```\n- [x] ثاني\n1. [ ] ثالث";
        string second = TaskListToggler.Toggle(text, 1)!.ApplyTo(text);
        Assert.Contains("- [ ] ثاني", second);

        string third = TaskListToggler.Toggle(text, 2)!.ApplyTo(text);
        Assert.Contains("1. [x] ثالث", third);

        Assert.Null(TaskListToggler.Toggle(text, 3));
    }

    [Fact]
    public void Toggle_HandlesCrLf()
    {
        const string text = "- [ ]\r\n- [ ] b";
        Assert.Equal("- [x]\r\n- [ ] b", TaskListToggler.Toggle(text, 0)!.ApplyTo(text));
    }
}

public class LineEndingsAndStatsTests
{
    [Fact]
    public void Normalize_ConvertsMixedLineEndings()
    {
        Assert.Equal("a\r\nb\r\nc\r\nd", LineEndings.Normalize("a\nb\r\nc\rd", LineEndings.CrLf));
        Assert.Equal("a\nb", LineEndings.Normalize("a\r\nb", LineEndings.Lf));
    }

    [Fact]
    public void Detect_FindsFirstLineEnding()
    {
        Assert.Equal(LineEndings.Lf, LineEndings.Detect("a\nb\r\n"));
        Assert.Equal(LineEndings.CrLf, LineEndings.Detect("a\r\nb"));
    }

    [Fact]
    public void Stats_CountsWordsIgnoringMarkdownSymbols()
    {
        DocumentStats stats = DocumentStats.Compute("# عنوان رئيسي\r\n\r\n- نقطة أولى\r\n- hello world");
        Assert.Equal(6, stats.Words);
        Assert.Equal(4, stats.Lines);
        Assert.Equal(1, stats.ReadingMinutes);
    }
}

public class MarkdownRendererTests
{
    private readonly MarkdownRenderer _renderer = new();

    [Fact]
    public void Auto_AddsDirAutoToTextBlocks()
    {
        string html = _renderer.RenderBody("# عنوان\n\nفقرة\n\n- عنصر\n\n> اقتباس", TextDirection.Auto);
        Assert.Contains("<h1 id=\"عنوان\" dir=\"auto\">", html);
        Assert.Contains("<p dir=\"auto\">فقرة</p>", html);
        Assert.Contains("<li dir=\"auto\">", html);
        Assert.Contains("<blockquote dir=\"auto\">", html);
    }

    [Fact]
    public void ExplicitDirection_DoesNotAddDirAttributes()
    {
        string html = _renderer.RenderBody("فقرة", TextDirection.RightToLeft);
        Assert.DoesNotContain("dir=", html);
    }

    [Fact]
    public void RendersGfmFeatures()
    {
        string html = _renderer.RenderBody(
            "| a | b |\n|---|---|\n| 1 | 2 |\n\n- [x] done\n\n~~strike~~\n\n$x^2$\n\n```mermaid\ngraph TD; A-->B\n```\n\n> [!NOTE]\n> ملاحظة\n\n:smile:",
            TextDirection.LeftToRight);

        Assert.Contains("<table>", html);
        Assert.Contains("type=\"checkbox\"", html);
        Assert.Contains("<del>strike</del>", html);
        Assert.Contains("class=\"math\"", html);
        Assert.Contains("class=\"mermaid\"", html);
        Assert.Contains("markdown-alert", html);
        Assert.Contains("😄", html);
    }

    [Fact]
    public void YamlFrontMatter_IsNotRendered()
    {
        string html = _renderer.RenderBody("---\ntitle: test\n---\n\nbody", TextDirection.LeftToRight);
        Assert.DoesNotContain("title: test", html);
        Assert.Contains("body", html);
    }

    [Fact]
    public void ExportBuilder_ProducesStandaloneDocument()
    {
        string html = HtmlExportBuilder.Build("دليل <1>", "<p>x</p>", TextDirection.Auto, TextDirection.RightToLeft, "body{}");
        Assert.StartsWith("<!DOCTYPE html>", html);
        Assert.Contains("<html lang=\"ar\" dir=\"rtl\"", html);
        Assert.Contains("<title>دليل &lt;1&gt;</title>", html);
        Assert.Contains("<article id=\"content\" class=\"markdown-body\">", html);
        Assert.Contains("body{}", html);
    }
}

public class MarkdownFileTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ms-tests-" + Guid.NewGuid().ToString("N"));

    public MarkdownFileTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public async Task SaveAndLoad_PreservesEncodingAndLineEndings()
    {
        string path = Path.Combine(_dir, "a.md");
        await File.WriteAllBytesAsync(path, [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes("سطر\nline")]);

        MarkdownFileContent loaded = await MarkdownFile.LoadAsync(path);
        Assert.Equal("سطر\r\nline", loaded.Text);
        Assert.Equal(LineEndings.Lf, loaded.LineEnding);
        Assert.Equal("UTF-8 BOM", MarkdownFile.DisplayName(loaded.Encoding));

        await MarkdownFile.SaveAsync(path, loaded.Text + "\r\nnew", loaded.LineEnding, loaded.Encoding);
        byte[] bytes = await File.ReadAllBytesAsync(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Equal("سطر\nline\nnew", Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
        Assert.False(File.Exists(path + ".mstmp"));
    }

    [Fact]
    public void Decode_FallsBackToWindows1256ForLegacyArabic()
    {
        MarkdownFile.IsMarkdownPath("x.md"); // ensures the code-pages provider is registered
        byte[] legacy = Encoding.GetEncoding(1256).GetBytes("مرحبا");
        var (text, encoding) = MarkdownFile.Decode(legacy);
        Assert.Equal("مرحبا", text);
        Assert.Equal(1256, encoding.CodePage);
    }

    [Fact]
    public void JsonStore_RoundTripsAndRecoversFromCorruption()
    {
        string path = Path.Combine(_dir, "settings.json");
        var store = new JsonFileStore<AppSettings>(path);
        Assert.True(store.Save(new AppSettings { IsDarkTheme = true, DefaultDirection = TextDirection.RightToLeft }));

        AppSettings loaded = store.Load();
        Assert.True(loaded.IsDarkTheme);
        Assert.Equal(TextDirection.RightToLeft, loaded.DefaultDirection);

        File.WriteAllText(path, "{ not json");
        string? error = null;
        var recovering = new JsonFileStore<AppSettings>(path, (_, message) => error = message);
        Assert.False(recovering.Load().IsDarkTheme);
        Assert.NotNull(error);
        Assert.True(File.Exists(path + ".bad"));
    }
}
