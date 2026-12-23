using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarkdownStudio.App.Services;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Rendering;
using MarkdownStudio.Core.Text;
using MaterialDesignThemes.Wpf;
using Serilog;

namespace MarkdownStudio.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private static readonly HttpClient SharedHttpClient = CreateHttpClient();

    private readonly JsonFileStore<AppSettings> _settingsStore;
    private readonly JsonFileStore<SessionState> _sessionStore;
    private readonly MarkdownRenderer _renderer = new();
    private readonly DispatcherTimer _renderDebounceTimer;

    [ObservableProperty]
    private DocumentViewModel? _activeDocument;

    [ObservableProperty]
    private bool _isDarkTheme;

    [ObservableProperty]
    private ViewMode _currentViewMode = ViewMode.Split;

    [ObservableProperty]
    private bool _syncScroll = true;

    [ObservableProperty]
    private bool _wordWrap = true;

    [ObservableProperty]
    private double _editorFontSize = 15;

    [ObservableProperty]
    private bool _isUrlImportOpen;

    [ObservableProperty]
    private string _importUrlText = string.Empty;

    [ObservableProperty]
    private bool _isImportingUrl;

    [ObservableProperty]
    private bool _isTablePickerOpen;

    public MainViewModel()
    {
        _settingsStore = new JsonFileStore<AppSettings>(
            AppPaths.SettingsFile,
            (ex, msg) => Log.Warning(ex, "{Message}", msg));

        _sessionStore = new JsonFileStore<SessionState>(
            AppPaths.SessionFile,
            (ex, msg) => Log.Warning(ex, "{Message}", msg));

        Settings = _settingsStore.Load();
        _isDarkTheme = Settings.IsDarkTheme;
        _currentViewMode = Settings.ViewMode;
        _syncScroll = Settings.SyncScroll;
        _wordWrap = Settings.WordWrap;
        _editorFontSize = Math.Clamp(Settings.EditorFontSize, 11, 28);

        MessageQueue = new SnackbarMessageQueue(TimeSpan.FromSeconds(2.6));
        FindReplace = new FindReplaceViewModel(() => ActiveDocument, Notify);

        _renderDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        _renderDebounceTimer.Tick += (_, _) =>
        {
            _renderDebounceTimer.Stop();
            RenderNow();
        };
    }

    public ObservableCollection<DocumentViewModel> Documents { get; } = [];

    public AppSettings Settings { get; }

    public SnackbarMessageQueue MessageQueue { get; }

    public FindReplaceViewModel FindReplace { get; }

    public event Action<string, TextDirection, TextDirection, bool, string?>? PreviewRenderRequested;

    public event Action<bool>? ThemeChanged;

    public Func<string, Task<bool>>? ExportPdfHandler { get; set; }

    public Action? PrintHandler { get; set; }

    public bool IsEditorVisible => CurrentViewMode is ViewMode.Editor or ViewMode.Split;

    public bool IsPreviewVisible => CurrentViewMode is ViewMode.Preview or ViewMode.Split;

    public bool IsSplitMode => CurrentViewMode == ViewMode.Split;

    public bool IsEditorOnlyMode => CurrentViewMode == ViewMode.Editor;

    public bool IsPreviewOnlyMode => CurrentViewMode == ViewMode.Preview;

    public bool IsAutoDirection => ActiveDocument?.DirectionMode == TextDirection.Auto;

    public bool IsRtlDirection => ActiveDocument?.DirectionMode == TextDirection.RightToLeft;

    public bool IsLtrDirection => ActiveDocument?.DirectionMode == TextDirection.LeftToRight;

    public string WindowTitle =>
        ActiveDocument is null
            ? "Markdown Studio"
            : $"{ActiveDocument.TabHeader} — Markdown Studio";

    public void Notify(string message)
    {
        if (!string.IsNullOrWhiteSpace(message))
        {
            MessageQueue.Enqueue(message);
        }
    }

    public async Task InitializeAsync(IReadOnlyList<string> startupArgs)
    {
        ThemeService.ApplyTheme(IsDarkTheme);
        await RestoreSessionAsync();

        foreach (string arg in startupArgs)
        {
            if (File.Exists(arg))
            {
                await OpenFilePathAsync(arg);
            }
        }

        if (Documents.Count == 0)
        {
            await OpenWelcomeOrNewAsync();
        }

        ActiveDocument ??= Documents.FirstOrDefault();
        RenderNow();
    }

    [RelayCommand]
    public void NewDocument()
    {
        int nextUntitled = NextUntitledNumber();
        var doc = new DocumentViewModel(
            initialText: string.Empty,
            filePath: null,
            untitledNumber: nextUntitled,
            directionMode: Settings.DefaultDirection);

        AttachDocument(doc);
        Documents.Add(doc);
        ActiveDocument = doc;
    }

    [RelayCommand]
    public async Task OpenWelcomeDocumentAsync()
    {
        if (File.Exists(AppPaths.WelcomeMarkdownFile))
        {
            string welcomeText = await File.ReadAllTextAsync(AppPaths.WelcomeMarkdownFile);
            var doc = new DocumentViewModel(
                initialText: LineEndings.Normalize(welcomeText, LineEndings.CrLf),
                filePath: null,
                untitledNumber: NextUntitledNumber(),
                directionMode: TextDirection.Auto);
            AttachDocument(doc);
            Documents.Add(doc);
            ActiveDocument = doc;
            Notify("تم فتح دليل البداية السريعة.");
        }
        else
        {
            NewDocument();
        }
    }

    [RelayCommand]
    public async Task OpenFilesAsync()
    {
        string[]? files = DialogService.PickOpenMarkdownFiles();
        if (files is null || files.Length == 0)
        {
            return;
        }

        foreach (string file in files)
        {
            await OpenFilePathAsync(file);
        }
    }

    public async Task OpenFilePathAsync(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        string fullPath = Path.GetFullPath(path);
        DocumentViewModel? existing = Documents.FirstOrDefault(d =>
            !string.IsNullOrWhiteSpace(d.FilePath) &&
            string.Equals(Path.GetFullPath(d.FilePath), fullPath, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            ActiveDocument = existing;
            return;
        }

        try
        {
            MarkdownFileContent loaded = await MarkdownFile.LoadAsync(fullPath);
            var doc = new DocumentViewModel(
                initialText: loaded.Text,
                filePath: fullPath,
                untitledNumber: 0,
                directionMode: Settings.DefaultDirection)
            {
                LineEnding = loaded.LineEnding,
                Encoding = loaded.Encoding,
            };
            doc.MarkSaved(fullPath);

            // Replace a single untouched empty tab when opening a real file.
            if (Documents.Count == 1 &&
                Documents[0].FilePath is null &&
                !Documents[0].IsDirty &&
                string.IsNullOrEmpty(Documents[0].Text))
            {
                DetachDocument(Documents[0]);
                Documents.Clear();
            }

            AttachDocument(doc);
            Documents.Add(doc);
            ActiveDocument = doc;
            Notify($"تم فتح «{doc.Title}»");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to open file '{Path}'.", fullPath);
            Notify($"تعذر فتح الملف: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task<bool> SaveAsync()
    {
        if (ActiveDocument is null)
        {
            return false;
        }

        return await SaveDocumentAsync(ActiveDocument, forcePickPath: false);
    }

    [RelayCommand]
    public async Task<bool> SaveAsAsync()
    {
        if (ActiveDocument is null)
        {
            return false;
        }

        return await SaveDocumentAsync(ActiveDocument, forcePickPath: true);
    }

    public async Task<bool> SaveDocumentAsync(DocumentViewModel doc, bool forcePickPath)
    {
        string? targetPath = doc.FilePath;
        if (forcePickPath || string.IsNullOrWhiteSpace(targetPath))
        {
            targetPath = DialogService.PickSaveMarkdownFile(doc.Title);
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return false;
            }
        }

        try
        {
            await MarkdownFile.SaveAsync(targetPath, doc.Text, doc.LineEnding, doc.Encoding);
            doc.MarkSaved(targetPath);
            OnPropertyChanged(nameof(WindowTitle));
            RenderNow();
            Notify($"تم الحفظ: {doc.Title}");
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to save '{Path}'.", targetPath);
            Notify($"فشل حفظ الملف: {ex.Message}");
            return false;
        }
    }

    [RelayCommand]
    public void DuplicateTab(DocumentViewModel? doc)
    {
        doc ??= ActiveDocument;
        if (doc is null)
        {
            return;
        }

        var copy = new DocumentViewModel(
            initialText: doc.Text,
            filePath: null,
            untitledNumber: NextUntitledNumber(),
            directionMode: doc.DirectionMode)
        {
            LineEnding = doc.LineEnding,
            Encoding = doc.Encoding,
        };
        copy.MarkDirtyFromSession();
        AttachDocument(copy);
        Documents.Add(copy);
        ActiveDocument = copy;
        Notify("تم تكرار التبويب.");
    }

    [RelayCommand]
    public async Task CloseTabAsync(DocumentViewModel? doc)
    {
        doc ??= ActiveDocument;
        if (doc is null)
        {
            return;
        }

        if (doc.IsDirty)
        {
            UnsavedDecision decision = DialogService.ConfirmUnsavedChanges(doc.Title);
            if (decision == UnsavedDecision.Cancel)
            {
                return;
            }

            if (decision == UnsavedDecision.Save)
            {
                bool saved = await SaveDocumentAsync(doc, forcePickPath: false);
                if (!saved)
                {
                    return;
                }
            }
        }

        int index = Documents.IndexOf(doc);
        DetachDocument(doc);
        Documents.Remove(doc);

        if (Documents.Count == 0)
        {
            NewDocument();
        }
        else if (ReferenceEquals(ActiveDocument, doc) || ActiveDocument is null)
        {
            ActiveDocument = Documents[Math.Clamp(index, 0, Documents.Count - 1)];
        }
    }

    [RelayCommand]
    public void ToggleBold() => ApplyInlineWrap("**", "نص عريض");

    [RelayCommand]
    public void ToggleItalic() => ApplyInlineWrap("*", "نص مائل");

    [RelayCommand]
    public void ToggleStrikethrough() => ApplyInlineWrap("~~", "نص مشطوب");

    [RelayCommand]
    public void ToggleInlineCode() => ApplyInlineWrap("`", "code");

    [RelayCommand]
    public void SetHeading(string? levelParam)
    {
        if (ActiveDocument is null || !int.TryParse(levelParam, out int level))
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.SetHeading(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            Math.Clamp(level, 1, 6)));
    }

    [RelayCommand]
    public void ToggleBulletList() => ApplyLinePrefix(LinePrefixKind.Bullet);

    [RelayCommand]
    public void ToggleNumberedList() => ApplyLinePrefix(LinePrefixKind.Numbered);

    [RelayCommand]
    public void ToggleTaskList() => ApplyLinePrefix(LinePrefixKind.Task);

    [RelayCommand]
    public void ToggleQuote() => ApplyLinePrefix(LinePrefixKind.Quote);

    [RelayCommand]
    public void InsertCodeBlock()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.InsertCodeBlock(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            LineEndings.CrLf));
    }

    [RelayCommand]
    public void InsertHorizontalRule()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.InsertHorizontalRule(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            LineEndings.CrLf));
    }

    [RelayCommand]
    public void InsertLink()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.InsertLink(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            image: false,
            textPlaceholder: "عنوان الرابط"));
    }

    [RelayCommand]
    public void InsertImage()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.InsertLink(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            image: true,
            textPlaceholder: "وصف الصورة"));
    }

    public void InsertTable(int rows, int columns)
    {
        IsTablePickerOpen = false;
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.InsertTable(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            rows: rows + 1, // picker rows count data rows; BuildTable includes header row
            columns: columns,
            newline: LineEndings.CrLf));
    }

    [RelayCommand]
    public void SetDirection(string? modeParam)
    {
        if (ActiveDocument is null)
        {
            return;
        }

        TextDirection mode = modeParam?.ToUpperInvariant() switch
        {
            "RTL" or "RIGHTTOLEFT" => TextDirection.RightToLeft,
            "LTR" or "LEFTTORIGHT" => TextDirection.LeftToRight,
            _ => TextDirection.Auto,
        };

        ActiveDocument.DirectionMode = mode;
        RefreshDirectionFlags();
    }

    [RelayCommand]
    public void CycleDirection()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.DirectionMode = ActiveDocument.DirectionMode switch
        {
            TextDirection.Auto => TextDirection.RightToLeft,
            TextDirection.RightToLeft => TextDirection.LeftToRight,
            _ => TextDirection.Auto,
        };
        RefreshDirectionFlags();
        Notify($"اتجاه المستند: {ActiveDocument.DirectionDisplay}");
    }

    [RelayCommand]
    public void SetViewMode(string? modeParam)
    {
        CurrentViewMode = modeParam?.ToUpperInvariant() switch
        {
            "EDITOR" => ViewMode.Editor,
            "PREVIEW" => ViewMode.Preview,
            _ => ViewMode.Split,
        };
    }

    [RelayCommand]
    public void ToggleTheme() => IsDarkTheme = !IsDarkTheme;

    [RelayCommand]
    public void ZoomInFont() => EditorFontSize = Math.Min(28, EditorFontSize + 1);

    [RelayCommand]
    public void ZoomOutFont() => EditorFontSize = Math.Max(11, EditorFontSize - 1);

    [RelayCommand]
    public void OpenFind() => FindReplace.OpenFind();

    [RelayCommand]
    public void OpenReplace() => FindReplace.OpenReplace();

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

        string normalizedUrl = DialogService.NormalizeMarkdownUrl(ImportUrlText);
        if (!Uri.TryCreate(normalizedUrl, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            Notify("الرابط يجب أن يبدأ بـ http:// أو https://");
            return;
        }

        IsImportingUrl = true;
        try
        {
            string content = await SharedHttpClient.GetStringAsync(uri);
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
            if (Uri.TryCreate(href, UriKind.Absolute, out Uri? abs) &&
                (abs.Scheme == Uri.UriSchemeHttp || abs.Scheme == Uri.UriSchemeHttps || abs.Scheme == Uri.UriSchemeMailto))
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

    public void SaveSettingsAndSession(WindowPlacement? placement = null)
    {
        Settings.IsDarkTheme = IsDarkTheme;
        Settings.ViewMode = CurrentViewMode;
        Settings.SyncScroll = SyncScroll;
        Settings.WordWrap = WordWrap;
        Settings.EditorFontSize = EditorFontSize;
        if (placement is not null)
        {
            Settings.Window = placement;
        }

        _settingsStore.Save(Settings);

        var session = new SessionState
        {
            ActiveIndex = ActiveDocument is null ? 0 : Math.Max(0, Documents.IndexOf(ActiveDocument)),
            Documents = Documents.Select(d => d.ToSessionDocument()).ToList(),
        };
        _sessionStore.Save(session);
    }

    public void RenderNow()
    {
        if (ActiveDocument is null)
        {
            return;
        }

        string html = _renderer.RenderBody(ActiveDocument.Text, ActiveDocument.DirectionMode);
        PreviewRenderRequested?.Invoke(
            html,
            ActiveDocument.DirectionMode,
            ActiveDocument.ResolvedDirection,
            IsDarkTheme,
            ActiveDocument.FilePath);
    }

    partial void OnActiveDocumentChanged(DocumentViewModel? value)
    {
        OnPropertyChanged(nameof(WindowTitle));
        RefreshDirectionFlags();
        FindReplace.RefreshCount();
        RenderNow();
    }

    partial void OnIsDarkThemeChanged(bool value)
    {
        ThemeService.ApplyTheme(value);
        ThemeChanged?.Invoke(value);
    }

    partial void OnCurrentViewModeChanged(ViewMode value)
    {
        OnPropertyChanged(nameof(IsEditorVisible));
        OnPropertyChanged(nameof(IsPreviewVisible));
        OnPropertyChanged(nameof(IsSplitMode));
        OnPropertyChanged(nameof(IsEditorOnlyMode));
        OnPropertyChanged(nameof(IsPreviewOnlyMode));
    }

    private void ApplyInlineWrap(string marker, string placeholder)
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.ToggleWrap(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            marker,
            placeholder));
    }

    private void ApplyLinePrefix(LinePrefixKind kind)
    {
        if (ActiveDocument is null)
        {
            return;
        }

        ActiveDocument.ApplyEdit(MarkdownEditing.ToggleLinePrefix(
            ActiveDocument.Text,
            ActiveDocument.CaretIndex,
            ActiveDocument.SelectionLength,
            kind));
    }

    private void AttachDocument(DocumentViewModel doc)
    {
        doc.ContentOrDirectionChanged += OnDocumentContentOrDirectionChanged;
        doc.PropertyChanged += OnDocumentPropertyChanged;
    }

    private void DetachDocument(DocumentViewModel doc)
    {
        doc.ContentOrDirectionChanged -= OnDocumentContentOrDirectionChanged;
        doc.PropertyChanged -= OnDocumentPropertyChanged;
    }

    private void OnDocumentContentOrDirectionChanged()
    {
        RefreshDirectionFlags();
        FindReplace.RefreshCount();
        _renderDebounceTimer.Stop();
        _renderDebounceTimer.Start();
    }

    private void OnDocumentPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (ReferenceEquals(sender, ActiveDocument) &&
            (e.PropertyName == nameof(DocumentViewModel.TabHeader) || e.PropertyName == nameof(DocumentViewModel.Title)))
        {
            OnPropertyChanged(nameof(WindowTitle));
        }
    }

    private void RefreshDirectionFlags()
    {
        OnPropertyChanged(nameof(IsAutoDirection));
        OnPropertyChanged(nameof(IsRtlDirection));
        OnPropertyChanged(nameof(IsLtrDirection));
    }

    private int NextUntitledNumber()
    {
        int n = 1;
        while (Documents.Any(d => d.UntitledNumber == n))
        {
            n++;
        }

        return n;
    }

    private async Task RestoreSessionAsync()
    {
        SessionState session = _sessionStore.Load();
        if (session.Documents.Count == 0)
        {
            return;
        }

        foreach (SessionDocument item in session.Documents)
        {
            try
            {
                DocumentViewModel? doc = null;
                if (!string.IsNullOrWhiteSpace(item.FilePath) && File.Exists(item.FilePath))
                {
                    MarkdownFileContent loaded = await MarkdownFile.LoadAsync(item.FilePath);
                    string text = item.UnsavedText is not null
                        ? LineEndings.Normalize(item.UnsavedText, LineEndings.CrLf)
                        : loaded.Text;

                    doc = new DocumentViewModel(text, item.FilePath, 0, item.Direction)
                    {
                        LineEnding = loaded.LineEnding,
                        Encoding = loaded.Encoding,
                    };

                    if (item.UnsavedText is null)
                    {
                        doc.MarkSaved(item.FilePath);
                    }
                    else
                    {
                        doc.MarkDirtyFromSession();
                    }
                }
                else if (!string.IsNullOrEmpty(item.UnsavedText))
                {
                    doc = new DocumentViewModel(
                        LineEndings.Normalize(item.UnsavedText, LineEndings.CrLf),
                        filePath: null,
                        untitledNumber: item.UntitledNumber > 0 ? item.UntitledNumber : NextUntitledNumber(),
                        directionMode: item.Direction)
                    {
                        LineEnding = item.LineEnding,
                        Encoding = MarkdownFile.FromStoredName(item.CodePage, item.HasBom),
                    };
                    doc.MarkDirtyFromSession();
                }

                if (doc is not null)
                {
                    AttachDocument(doc);
                    Documents.Add(doc);
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Skipped restoring session document '{Path}'.", item.FilePath);
            }
        }

        if (Documents.Count > 0)
        {
            ActiveDocument = Documents[Math.Clamp(session.ActiveIndex, 0, Documents.Count - 1)];
        }
    }

    private async Task OpenWelcomeOrNewAsync()
    {
        if (!File.Exists(AppPaths.SessionFile) && File.Exists(AppPaths.WelcomeMarkdownFile))
        {
            await OpenWelcomeDocumentAsync();
        }
        else
        {
            NewDocument();
        }
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MarkdownStudio/1.0");
        return client;
    }
}
