using System.IO;
using System.Text;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using MarkdownStudio.Core.IO;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.App.ViewModels;

public sealed partial class DocumentViewModel : ObservableObject
{
    private string _savedText = string.Empty;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private string? _filePath;

    [ObservableProperty]
    private int _untitledNumber;

    [ObservableProperty]
    private bool _isDirty;

    [ObservableProperty]
    private TextDirection _directionMode = TextDirection.Auto;

    [ObservableProperty]
    private TextDirection _resolvedDirection = TextDirection.RightToLeft;

    [ObservableProperty]
    private string _lineEnding = LineEndings.CrLf;

    [ObservableProperty]
    private Encoding _encoding = new UTF8Encoding(false);

    [ObservableProperty]
    private DocumentStats _stats = DocumentStats.Empty;

    [ObservableProperty]
    private int _caretIndex;

    [ObservableProperty]
    private int _selectionLength;

    [ObservableProperty]
    private int _caretLine = 1;

    [ObservableProperty]
    private int _caretColumn = 1;

    public DocumentViewModel(string initialText, string? filePath, int untitledNumber, TextDirection directionMode)
    {
        _filePath = filePath;
        _untitledNumber = untitledNumber;
        _directionMode = directionMode;
        _savedText = initialText;
        _text = initialText;
        RecalculateState();
    }

    public event Action? ContentOrDirectionChanged;

    /// <summary>
    /// Attached by the editor adapter so edits are applied through the TextBox selection (keeping native Undo/Redo).
    /// </summary>
    public Action<TextEdit>? ApplyEditHandler { get; set; }

    public Action<int, int>? SelectRangeHandler { get; set; }

    public string Title =>
        !string.IsNullOrWhiteSpace(FilePath)
            ? Path.GetFileName(FilePath)
            : UntitledNumber > 0 ? $"مستند غير معنون {UntitledNumber}" : "مستند غير معنون";

    public string TabHeader => IsDirty ? $"{Title} •" : Title;

    public string ToolTipText => !string.IsNullOrWhiteSpace(FilePath) ? FilePath : Title;

    public FlowDirection EditorFlowDirection =>
        ResolvedDirection == TextDirection.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

    public string EncodingDisplay => MarkdownFile.DisplayName(Encoding);

    public string LineEndingDisplay => LineEndings.DisplayName(LineEnding);

    public string DirectionDisplay => DirectionMode switch
    {
        TextDirection.RightToLeft => "RTL (يمين لليسار)",
        TextDirection.LeftToRight => "LTR (يسار لليمين)",
        _ => ResolvedDirection == TextDirection.RightToLeft ? "تلقائي (RTL)" : "تلقائي (LTR)",
    };

    public void ApplyEdit(TextEdit edit)
    {
        if (edit is null)
        {
            throw new ArgumentNullException(nameof(edit));
        }
        if (ApplyEditHandler is not null)
        {
            ApplyEditHandler(edit);
        }
        else
        {
            Text = edit.ApplyTo(Text);
            CaretIndex = edit.SelectionStart;
            SelectionLength = edit.SelectionLength;
        }
    }

    public void SelectRange(int start, int length)
    {
        CaretIndex = start;
        SelectionLength = length;
        SelectRangeHandler?.Invoke(start, length);
    }

    public void MarkSaved(string? newFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(newFilePath))
        {
            FilePath = newFilePath;
        }

        _savedText = Text;
        IsDirty = false;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(TabHeader));
        OnPropertyChanged(nameof(ToolTipText));
    }

    public void MarkDirtyFromSession()
    {
        _savedText = string.Empty;
        IsDirty = true;
        OnPropertyChanged(nameof(TabHeader));
    }

    public SessionDocument ToSessionDocument() => new()
    {
        FilePath = FilePath,
        UnsavedText = IsDirty || string.IsNullOrWhiteSpace(FilePath) ? Text : null,
        UntitledNumber = UntitledNumber,
        Direction = DirectionMode,
        LineEnding = LineEnding,
        CodePage = Encoding.CodePage,
        HasBom = Encoding.GetPreamble().Length > 0,
        CaretIndex = CaretIndex,
    };

    public void UpdateCaretMetrics(int caretIndex, int selectionLength)
    {
        CaretIndex = Math.Clamp(caretIndex, 0, Text.Length);
        SelectionLength = Math.Clamp(selectionLength, 0, Text.Length - CaretIndex);

        int line = 1;
        int lastNewLine = -1;
        for (int i = 0; i < CaretIndex; i++)
        {
            if (Text[i] == '\n')
            {
                line++;
                lastNewLine = i;
            }
        }

        CaretLine = line;
        CaretColumn = CaretIndex - lastNewLine;
    }

    partial void OnTextChanged(string value)
    {
        IsDirty = !string.Equals(value, _savedText, StringComparison.Ordinal);
        RecalculateState();
        ContentOrDirectionChanged?.Invoke();
    }

    partial void OnDirectionModeChanged(TextDirection value)
    {
        RecalculateState();
        ContentOrDirectionChanged?.Invoke();
    }

    partial void OnFilePathChanged(string? value)
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(TabHeader));
        OnPropertyChanged(nameof(ToolTipText));
    }

    partial void OnIsDirtyChanged(bool value) => OnPropertyChanged(nameof(TabHeader));

    partial void OnEncodingChanged(Encoding value) => OnPropertyChanged(nameof(EncodingDisplay));

    partial void OnLineEndingChanged(string value) => OnPropertyChanged(nameof(LineEndingDisplay));

    private void RecalculateState()
    {
        Stats = DocumentStats.Compute(Text);
        ResolvedDirection = DirectionDetector.Resolve(DirectionMode, Text, fallback: TextDirection.RightToLeft);
        OnPropertyChanged(nameof(EditorFlowDirection));
        OnPropertyChanged(nameof(DirectionDisplay));
    }
}
