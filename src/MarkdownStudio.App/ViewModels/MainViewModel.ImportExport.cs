using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using MarkdownStudio.App.Services;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Rendering;
using MarkdownStudio.Core.Text;
using Serilog;

namespace MarkdownStudio.App.ViewModels;

// URL import, HTML/PDF export, printing, clipboard and preview links.
public sealed partial class MainViewModel
{
    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    [RelayCommand]
    public void OpenUrlImport()
    {
        ImportUrlText = string.Empty;
        IsUrlImportOpen = true;
    }

    [RelayCommand]
    public void CancelUrlImport()
    {
        IsUrlImportOpen = false;
    }

    [RelayCommand]
    public async Task ConfirmUrlImportAsync()
    {
        if (string.IsNullOrWhiteSpace(ImportUrlText))
        {
            Notify("يرجى إدخال رابط صحيح.");
            return;
        }

        string normalizedUrl = MarkdownUrl.Normalize(ImportUrlText);
        if (!MarkdownUrl.IsImportable(normalizedUrl))
        {
            Notify("الرابط يجب أن يبدأ بـ http:// أو https://");
            return;
        }

        IsImportingUrl = true;
        try
        {
            string content = await SharedHttpClient.GetStringAsync(normalizedUrl);
            var doc = new DocumentViewModel(
                initialText: LineEndings.Normalize(content, LineEndings.CrLf),
                filePath: null,
                untitledNumber: NextUntitledNumber(),
                directionMode: Settings.DefaultDirection);
            doc.MarkDirtyFromSession();
            AttachDocument(doc);
            Documents.Add(doc);
            ActiveDocument = doc;
            IsUrlImportOpen = false;
            Notify("تم استيراد المستند من الرابط بنجاح.");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed importing Markdown from URL '{Url}'.", normalizedUrl);
            Notify($"تعذر جلب الرابط: {ex.Message}");
        }
        finally
        {
            IsImportingUrl = false;
        }
    }

    [RelayCommand]
    public async Task ExportHtmlAsync()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        string? destination = DialogService.PickExportHtmlFile(ActiveDocument.Title);
        if (string.IsNullOrWhiteSpace(destination))
        {
            return;
        }

        try
        {
            string css = File.Exists(AppPaths.PreviewCssFile)
                ? await File.ReadAllTextAsync(AppPaths.PreviewCssFile)
                : string.Empty;
            string body = _renderer.RenderBody(ActiveDocument.Text, ActiveDocument.DirectionMode);
            string fullHtml = HtmlExportBuilder.Build(
                ActiveDocument.Title,
                body,
                ActiveDocument.DirectionMode,
                ActiveDocument.ResolvedDirection,
                css,
                IsDarkTheme);

            await File.WriteAllTextAsync(destination, fullHtml);
            Notify($"تم تصدير HTML: {Path.GetFileName(destination)}");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "HTML export failed for '{Path}'.", destination);
            Notify($"فشل تصدير HTML: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task ExportPdfAsync()
    {
        if (ActiveDocument is null || ExportPdfHandler is null)
        {
            return;
        }

        string? destination = DialogService.PickExportPdfFile(ActiveDocument.Title);
        if (string.IsNullOrWhiteSpace(destination))
        {
            return;
        }

        RenderNow();
        bool ok = await ExportPdfHandler(destination);
        Notify(ok
            ? $"تم تصدير PDF: {Path.GetFileName(destination)}"
            : "تعذر تصدير ملف PDF.");
    }

    [RelayCommand]
    public void PrintDocument()
    {
        RenderNow();
        PrintHandler?.Invoke();
    }

    [RelayCommand]
    public void CopyHtml()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        try
        {
            string html = _renderer.RenderBody(ActiveDocument.Text, ActiveDocument.DirectionMode);
            Clipboard.SetText(html);
            Notify("تم نسخ كود HTML إلى الحافظة.");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Clipboard copy HTML failed.");
            Notify("تعذر النسخ إلى الحافظة.");
        }
    }

    [RelayCommand]
    public void CopyMarkdown()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        try
        {
            Clipboard.SetText(ActiveDocument.Text);
            Notify("تم نسخ نص Markdown إلى الحافظة.");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Clipboard copy Markdown failed.");
            Notify("تعذر النسخ إلى الحافظة.");
        }
    }

    public void OnTaskCheckboxToggled(int taskIndex)
    {
        if (ActiveDocument is null)
        {
            return;
        }

        TextEdit? edit = TaskListToggler.Toggle(ActiveDocument.Text, taskIndex);
        if (edit is not null)
        {
            ActiveDocument.ApplyEdit(edit);
        }
    }

    public async void OnPreviewLinkActivated(string href)
    {
        if (string.IsNullOrWhiteSpace(href))
        {
            return;
        }

        try
        {
            if (MarkdownUrl.IsExternalLink(href) &&
                Uri.TryCreate(href, UriKind.Absolute, out Uri? abs))
            {
                Process.Start(new ProcessStartInfo(abs.AbsoluteUri) { UseShellExecute = true });
                return;
            }

            if (!string.IsNullOrWhiteSpace(ActiveDocument?.FilePath))
            {
                string? folder = Path.GetDirectoryName(ActiveDocument.FilePath);
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    string candidate = Path.GetFullPath(Path.Combine(folder, Uri.UnescapeDataString(href)));
                    if (File.Exists(candidate))
                    {
                        if (MarkdownFile.IsMarkdownPath(candidate))
                        {
                            await OpenFilePathAsync(candidate);
                        }
                        else
                        {
                            Process.Start(new ProcessStartInfo(candidate) { UseShellExecute = true });
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not open link '{Href}'.", href);
            Notify("تعذر فتح الرابط.");
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MarkdownStudio/1.0");
        return client;
    }
}
