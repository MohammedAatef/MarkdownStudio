using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MarkdownStudio.App.ViewModels;
using MarkdownStudio.Core.Text;

namespace MarkdownStudio.App.Behaviors;

/// <summary>
/// Connects a WPF <see cref="TextBox"/> to a <see cref="DocumentViewModel"/>:
/// tracks caret/selection, applies <see cref="TextEdit"/> operations through <see cref="TextBox.SelectedText"/>
/// (preserving native Undo/Redo), and auto-continues Markdown lists on Enter.
/// </summary>
public static class EditorAdapter
{
    public static readonly DependencyProperty DocumentProperty =
        DependencyProperty.RegisterAttached(
            "Document",
            typeof(DocumentViewModel),
            typeof(EditorAdapter),
            new PropertyMetadata(null, OnDocumentChanged));

    public static DocumentViewModel? GetDocument(DependencyObject obj) =>
        (DocumentViewModel?)obj.GetValue(DocumentProperty);

    public static void SetDocument(DependencyObject obj, DocumentViewModel? value) =>
        obj.SetValue(DocumentProperty, value);

    private static void OnDocumentChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBox textBox)
        {
            return;
        }

        if (e.OldValue is DocumentViewModel oldDoc)
        {
            oldDoc.ApplyEditHandler = null;
            oldDoc.SelectRangeHandler = null;
        }

        textBox.SelectionChanged -= OnSelectionChanged;
        textBox.PreviewKeyDown -= OnPreviewKeyDown;
        textBox.Loaded -= OnLoaded;

        if (e.NewValue is DocumentViewModel newDoc)
        {
            Attach(textBox, newDoc);
            textBox.SelectionChanged += OnSelectionChanged;
            textBox.PreviewKeyDown += OnPreviewKeyDown;
            textBox.Loaded += OnLoaded;
        }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox && GetDocument(textBox) is DocumentViewModel doc)
        {
            Attach(textBox, doc);
        }
    }

    private static void Attach(TextBox textBox, DocumentViewModel doc)
    {
        doc.ApplyEditHandler = edit =>
        {
            int start = Math.Clamp(edit.Start, 0, textBox.Text.Length);
            int length = Math.Clamp(edit.Length, 0, textBox.Text.Length - start);

            textBox.Focus();
            textBox.Select(start, length);
            textBox.SelectedText = edit.Replacement;

            int selStart = Math.Clamp(edit.SelectionStart, 0, textBox.Text.Length);
            int selLength = Math.Clamp(edit.SelectionLength, 0, textBox.Text.Length - selStart);
            textBox.Select(selStart, selLength);
            doc.UpdateCaretMetrics(textBox.SelectionStart, textBox.SelectionLength);
        };

        doc.SelectRangeHandler = (start, length) =>
        {
            int safeStart = Math.Clamp(start, 0, textBox.Text.Length);
            int safeLength = Math.Clamp(length, 0, textBox.Text.Length - safeStart);
            textBox.Focus();
            textBox.Select(safeStart, safeLength);
            int lineIndex = textBox.GetLineIndexFromCharacterIndex(safeStart);
            if (lineIndex >= 0)
            {
                textBox.ScrollToLine(lineIndex);
            }
            doc.UpdateCaretMetrics(textBox.SelectionStart, textBox.SelectionLength);
        };
    }

    private static void OnSelectionChanged(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox && GetDocument(textBox) is DocumentViewModel doc)
        {
            doc.UpdateCaretMetrics(textBox.SelectionStart, textBox.SelectionLength);
        }
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || GetDocument(textBox) is not DocumentViewModel doc)
        {
            return;
        }

        if (e.Key == Key.Return && Keyboard.Modifiers == ModifierKeys.None && textBox.SelectionLength == 0)
        {
            TextEdit? edit = MarkdownEditing.ContinueList(textBox.Text, textBox.CaretIndex, LineEndings.CrLf);
            if (edit is not null)
            {
                doc.ApplyEdit(edit);
                e.Handled = true;
            }
        }
        else if (e.Key == Key.Tab && Keyboard.Modifiers == ModifierKeys.None && textBox.SelectionLength == 0)
        {
            int caret = textBox.CaretIndex;
            doc.ApplyEdit(new TextEdit(caret, 0, "  ", caret + 2, 0));
            e.Handled = true;
        }
    }
}
