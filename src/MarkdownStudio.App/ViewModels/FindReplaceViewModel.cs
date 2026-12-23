using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.App.ViewModels;

public sealed partial class FindReplaceViewModel : ObservableObject
{
    private readonly Func<DocumentViewModel?> _activeDocumentGetter;
    private readonly Action<string> _notify;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private bool _showReplace;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private string _replaceText = string.Empty;

    [ObservableProperty]
    private bool _matchCase;

    [ObservableProperty]
    private int _matchCount;

    public FindReplaceViewModel(Func<DocumentViewModel?> activeDocumentGetter, Action<string> notify)
    {
        _activeDocumentGetter = activeDocumentGetter;
        _notify = notify;
    }

    public string MatchSummary => string.IsNullOrEmpty(SearchQuery) ? string.Empty : $"{MatchCount} نتيجة";

    public void OpenFind()
    {
        IsOpen = true;
        ShowReplace = false;
        RefreshCount();
    }

    public void OpenReplace()
    {
        IsOpen = true;
        ShowReplace = true;
        RefreshCount();
    }

    [RelayCommand]
    public void Close() => IsOpen = false;

    [RelayCommand]
    public void FindNext()
    {
        DocumentViewModel? doc = _activeDocumentGetter();
        if (doc is null || string.IsNullOrEmpty(SearchQuery))
        {
            return;
        }

        int start = Math.Min(doc.Text.Length, doc.CaretIndex + doc.SelectionLength);
        int index = TextSearch.FindNext(doc.Text, SearchQuery, start, MatchCase);
        if (index >= 0)
        {
            doc.SelectRange(index, SearchQuery.Length);
        }
        else
        {
            _notify("لم يتم العثور على النص المطلوب.");
        }
    }

    [RelayCommand]
    public void FindPrevious()
    {
        DocumentViewModel? doc = _activeDocumentGetter();
        if (doc is null || string.IsNullOrEmpty(SearchQuery))
        {
            return;
        }

        int index = TextSearch.FindPrevious(doc.Text, SearchQuery, doc.CaretIndex, MatchCase);
        if (index >= 0)
        {
            doc.SelectRange(index, SearchQuery.Length);
        }
        else
        {
            _notify("لم يتم العثور على النص المطلوب.");
        }
    }

    [RelayCommand]
    public void ReplaceCurrent()
    {
        DocumentViewModel? doc = _activeDocumentGetter();
        if (doc is null || string.IsNullOrEmpty(SearchQuery))
        {
            return;
        }

        if (doc.SelectionLength > 0 &&
            doc.CaretIndex + doc.SelectionLength <= doc.Text.Length &&
            TextSearch.IsMatch(doc.Text.Substring(doc.CaretIndex, doc.SelectionLength), SearchQuery, MatchCase))
        {
            string replacement = ReplaceText ?? string.Empty;
            doc.ApplyEdit(new TextEdit(doc.CaretIndex, doc.SelectionLength, replacement, doc.CaretIndex + replacement.Length, 0));
            RefreshCount();
        }

        FindNext();
    }

    [RelayCommand]
    public void ReplaceAll()
    {
        DocumentViewModel? doc = _activeDocumentGetter();
        if (doc is null || string.IsNullOrEmpty(SearchQuery))
        {
            return;
        }

        (string updated, int count) = TextSearch.ReplaceAll(doc.Text, SearchQuery, ReplaceText ?? string.Empty, MatchCase);
        if (count == 0)
        {
            _notify("لا توجد نتائج لاستبدالها.");
            return;
        }

        doc.ApplyEdit(new TextEdit(0, doc.Text.Length, updated, Math.Min(doc.CaretIndex, updated.Length), 0));
        RefreshCount();
        _notify($"تم استبدال {count} موضع.");
    }

    public void RefreshCount()
    {
        DocumentViewModel? doc = _activeDocumentGetter();
        MatchCount = doc is null || string.IsNullOrEmpty(SearchQuery)
            ? 0
            : TextSearch.CountMatches(doc.Text, SearchQuery, MatchCase);
        OnPropertyChanged(nameof(MatchSummary));
    }

    partial void OnSearchQueryChanged(string value) => RefreshCount();

    partial void OnMatchCaseChanged(bool value) => RefreshCount();
}
