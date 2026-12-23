using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using MarkdownStudio.App.Services;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Rendering;
using MarkdownStudio.Core.Text;
using MaterialDesignThemes.Wpf;
using Serilog;

namespace MarkdownStudio.App.ViewModels;

/// <summary>
/// Root view model. The class is split by responsibility across partial files:
/// <c>MainViewModel.Documents.cs</c> (tabs, files, session), <c>MainViewModel.Editing.cs</c> (formatting and view state)
/// and <c>MainViewModel.ImportExport.cs</c> (URL import, export, clipboard, preview links).
/// </summary>
public sealed partial class MainViewModel : ObservableObject
{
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
        _editorFontSize = SettingsPolicy.ClampEditorFontSize(Settings.EditorFontSize);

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

    /// <summary>Persists the current settings and the open tabs (Hot Exit) before shutdown.</summary>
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

        var session = SessionPolicy.Create(
            Documents.Select(d => d.ToSessionDocument()).ToList(),
            ActiveDocument is null ? 0 : Documents.IndexOf(ActiveDocument));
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

    private void RefreshDirectionFlags()
    {
        OnPropertyChanged(nameof(IsAutoDirection));
        OnPropertyChanged(nameof(IsRtlDirection));
        OnPropertyChanged(nameof(IsLtrDirection));
    }
}
