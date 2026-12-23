using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using Microsoft.Win32;

namespace MarkdownStudio.App.Services;

public enum UnsavedDecision
{
    Save,
    Discard,
    Cancel,
}

public static class DialogService
{
    private const string MarkdownFilter = "ملفات Markdown (*.md;*.markdown;*.mdown;*.mkd;*.mdx)|*.md;*.markdown;*.mdown;*.mkd;*.mdx|ملفات نصية (*.txt)|*.txt|كل الملفات (*.*)|*.*";

    private static readonly Regex GitHubBlobRegex = new(
        @"^https?://github\.com/(?<owner>[^/]+)/(?<repo>[^/]+)/blob/(?<rest>.+)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string[]? PickOpenMarkdownFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "فتح ملف Markdown",
            Filter = MarkdownFilter,
            Multiselect = true,
        };

        return dialog.ShowDialog() == true ? dialog.FileNames : null;
    }

    public static string? PickSaveMarkdownFile(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "حفظ ملف Markdown",
            Filter = MarkdownFilter,
            DefaultExt = ".md",
            FileName = EnsureExtension(suggestedName, ".md"),
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public static string? PickExportHtmlFile(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "تصدير كملف HTML",
            Filter = "صفحة ويب HTML (*.html)|*.html",
            DefaultExt = ".html",
            FileName = EnsureExtension(Path.GetFileNameWithoutExtension(suggestedName), ".html"),
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public static string? PickExportPdfFile(string suggestedName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "تصدير كملف PDF",
            Filter = "مستند PDF (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            FileName = EnsureExtension(Path.GetFileNameWithoutExtension(suggestedName), ".pdf"),
        };

        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public static UnsavedDecision ConfirmUnsavedChanges(string documentTitle)
    {
        MessageBoxResult result = MessageBox.Show(
            $"توجد تعديلات غير محفوظة في «{documentTitle}».\nهل تريد حفظ التغييرات قبل الإغلاق؟",
            "حفظ التغييرات — Markdown Studio",
            MessageBoxButton.YesNoCancel,
            MessageBoxImage.Question,
            MessageBoxResult.Yes,
            MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign);

        return result switch
        {
            MessageBoxResult.Yes => UnsavedDecision.Save,
            MessageBoxResult.No => UnsavedDecision.Discard,
            _ => UnsavedDecision.Cancel,
        };
    }

    /// <summary>Converts standard GitHub blob links to raw links so importing a GitHub README URL works directly.</summary>
    public static string NormalizeMarkdownUrl(string url)
    {
        string trimmed = url.Trim();
        Match match = GitHubBlobRegex.Match(trimmed);
        if (match.Success)
        {
            return $"https://raw.githubusercontent.com/{match.Groups["owner"].Value}/{match.Groups["repo"].Value}/{match.Groups["rest"].Value}";
        }

        return trimmed;
    }

    private static string EnsureExtension(string fileName, string extension)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            return "مستند" + extension;
        }

        return Path.HasExtension(fileName) ? fileName : fileName + extension;
    }
}
