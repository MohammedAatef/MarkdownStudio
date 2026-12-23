using System.IO;
using CommunityToolkit.Mvvm.Input;
using MarkdownStudio.App.Services;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Text;
using Serilog;

namespace MarkdownStudio.App.ViewModels;

// Tabs, file operations and session restore.
public sealed partial class MainViewModel
{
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

    private int NextUntitledNumber() => UntitledNumber.Next(Documents.Select(d => d.UntitledNumber));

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
                RestoredDocument? restored = await SessionRestore.LoadAsync(item, NextUntitledNumber);
                if (restored is null)
                {
                    continue;
                }

                var doc = new DocumentViewModel(
                    restored.Text,
                    restored.FilePath,
                    restored.UntitledNumber,
                    restored.Direction)
                {
                    LineEnding = restored.LineEnding,
                    Encoding = restored.Encoding,
                };

                if (restored.IsDirty)
                {
                    doc.MarkDirtyFromSession();
                }
                else
                {
                    doc.MarkSaved(restored.FilePath);
                }

                AttachDocument(doc);
                Documents.Add(doc);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Skipped restoring session document '{Path}'.", item.FilePath);
            }
        }

        if (Documents.Count > 0)
        {
            ActiveDocument = Documents[SessionPolicy.NormalizeActiveIndex(session.ActiveIndex, Documents.Count)];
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
}
