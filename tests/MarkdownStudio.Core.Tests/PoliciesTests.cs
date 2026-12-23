using System.Text;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.Core.Tests;

public class UntitledNumberTests
{
    [Fact]
    public void Next_ReturnsLowestFreeNumber()
    {
        Assert.Equal(1, UntitledNumber.Next([]));
        Assert.Equal(2, UntitledNumber.Next([1]));
        Assert.Equal(3, UntitledNumber.Next([1, 2, 4]));
    }

    [Fact]
    public void Next_IgnoresZeroAndNegativeNumbers()
    {
        Assert.Equal(1, UntitledNumber.Next([0, -5]));
    }
}

public class SettingsPolicyTests
{
    [Theory]
    [InlineData(5, 11)]
    [InlineData(30, 28)]
    [InlineData(15, 15)]
    public void ClampEditorFontSize_RespectsBounds(double input, double expected)
    {
        Assert.Equal(expected, SettingsPolicy.ClampEditorFontSize(input));
    }

    [Theory]
    [InlineData(0.05, 0.15)]
    [InlineData(0.95, 0.85)]
    [InlineData(0.4, 0.4)]
    public void ClampSplitRatio_RespectsBounds(double input, double expected)
    {
        Assert.Equal(expected, SettingsPolicy.ClampSplitRatio(input));
    }

    [Fact]
    public void NonFiniteValues_FallBackToDefaults()
    {
        Assert.Equal(15, SettingsPolicy.ClampEditorFontSize(double.NaN));
        Assert.Equal(0.5, SettingsPolicy.ClampSplitRatio(double.NaN));
        Assert.Equal(15, SettingsPolicy.ClampEditorFontSize(double.PositiveInfinity));
    }

    [Fact]
    public void Normalize_ClampsAllNumericSettings()
    {
        var settings = new AppSettings { EditorFontSize = 99, SplitRatio = 0.01 };

        AppSettings result = SettingsPolicy.Normalize(settings);

        Assert.Same(settings, result);
        Assert.Equal(28, settings.EditorFontSize);
        Assert.Equal(0.15, settings.SplitRatio);
    }
}

public class SessionPolicyTests
{
    [Theory]
    [InlineData(-1, 3, 0)]
    [InlineData(0, 3, 0)]
    [InlineData(2, 3, 2)]
    [InlineData(10, 3, 2)]
    [InlineData(5, 0, 0)]
    public void NormalizeActiveIndex_ClampsToRange(int index, int count, int expected)
    {
        Assert.Equal(expected, SessionPolicy.NormalizeActiveIndex(index, count));
    }

    [Fact]
    public void Create_ClampsIndexAndCopiesDocuments()
    {
        var documents = new List<SessionDocument>
        {
            new() { FilePath = "a.md" },
            new() { FilePath = "b.md" },
        };

        SessionState session = SessionPolicy.Create(documents, activeIndex: 7);

        Assert.Equal(1, session.ActiveIndex);
        Assert.Equal(2, session.Documents.Count);
        Assert.NotSame(documents, session.Documents);
    }
}

public class MarkdownUrlTests
{
    [Fact]
    public void Normalize_ConvertsGitHubBlobToRaw()
    {
        Assert.Equal(
            "https://raw.githubusercontent.com/MohammedAatef/MarkdownStudio/main/README.md",
            MarkdownUrl.Normalize("https://github.com/MohammedAatef/MarkdownStudio/blob/main/README.md"));
    }

    [Fact]
    public void Normalize_TrimsAndLeavesOtherUrlsUntouched()
    {
        Assert.Equal("https://example.com/doc.md", MarkdownUrl.Normalize("  https://example.com/doc.md  "));
        Assert.Equal(string.Empty, MarkdownUrl.Normalize("   "));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("http://example.com/a.md", true)]
    [InlineData("ftp://example.com", false)]
    [InlineData("not a url", false)]
    [InlineData(null, false)]
    public void IsImportable_OnlyAllowsHttpAndHttps(string? url, bool expected)
    {
        Assert.Equal(expected, MarkdownUrl.IsImportable(url));
    }

    [Theory]
    [InlineData("https://example.com", true)]
    [InlineData("mailto:user@example.com", true)]
    [InlineData("file:///C:/test.md", false)]
    [InlineData("relative/path.md", false)]
    public void IsExternalLink_OnlyAllowsBrowserSchemes(string href, bool expected)
    {
        Assert.Equal(expected, MarkdownUrl.IsExternalLink(href));
    }
}

public class SessionRestoreTests
{
    private static string CreateTempMarkdown(string content)
    {
        string path = Path.Combine(Path.GetTempPath(), $"ms-test-{Guid.NewGuid():N}.md");
        File.WriteAllText(path, content, new UTF8Encoding(false));
        return path;
    }

    [Fact]
    public async Task LoadAsync_SavedFile_IsRestoredClean()
    {
        string path = CreateTempMarkdown("line1\nline2");
        try
        {
            var item = new SessionDocument { FilePath = path };

            RestoredDocument? restored = await SessionRestore.LoadAsync(item);

            Assert.NotNull(restored);
            Assert.Equal(path, restored.FilePath);
            Assert.Equal("line1\r\nline2", restored.Text);
            Assert.False(restored.IsDirty);
            Assert.Equal(65001, restored.Encoding.CodePage);
            Assert.Equal(0, restored.UntitledNumber);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_UnsavedTextOverridesFileAndMarksDirty()
    {
        string path = CreateTempMarkdown("on disk");
        try
        {
            var item = new SessionDocument { FilePath = path, UnsavedText = "edited\nbuffer" };

            RestoredDocument? restored = await SessionRestore.LoadAsync(item);

            Assert.NotNull(restored);
            Assert.Equal("edited\r\nbuffer", restored.Text);
            Assert.True(restored.IsDirty);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task LoadAsync_MissingFileWithBuffer_RestoresUntitledDirty()
    {
        var item = new SessionDocument
        {
            FilePath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.md"),
            UnsavedText = "draft",
            UntitledNumber = 3,
            Direction = TextDirection.LeftToRight,
            CodePage = 65001,
        };

        RestoredDocument? restored = await SessionRestore.LoadAsync(item);

        Assert.NotNull(restored);
        Assert.Null(restored.FilePath);
        Assert.Equal(3, restored.UntitledNumber);
        Assert.Equal(TextDirection.LeftToRight, restored.Direction);
        Assert.True(restored.IsDirty);
    }

    [Fact]
    public async Task LoadAsync_MissingFileWithoutBuffer_ReturnsNull()
    {
        var item = new SessionDocument { FilePath = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.md") };

        Assert.Null(await SessionRestore.LoadAsync(item));
    }

    [Fact]
    public async Task LoadAsync_UsesNextUntitledNumberCallbackWhenMissing()
    {
        var item = new SessionDocument { UnsavedText = "draft", UntitledNumber = 0 };

        RestoredDocument? restored = await SessionRestore.LoadAsync(item, () => 7);

        Assert.NotNull(restored);
        Assert.Equal(7, restored.UntitledNumber);
    }
}
