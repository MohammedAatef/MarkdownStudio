using CommunityToolkit.Mvvm.Input;
using MarkdownStudio.Core.Persistence;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.App.ViewModels;

// Toolbar formatting commands, direction/view mode/theme state and find & replace.
public sealed partial class MainViewModel
{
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
    public void ZoomInFont() => EditorFontSize = SettingsPolicy.ClampEditorFontSize(EditorFontSize + 1);

    [RelayCommand]
    public void ZoomOutFont() => EditorFontSize = SettingsPolicy.ClampEditorFontSize(EditorFontSize - 1);

    [RelayCommand]
    public void OpenFind() => FindReplace.OpenFind();

    [RelayCommand]
    public void OpenReplace() => FindReplace.OpenReplace();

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
}
