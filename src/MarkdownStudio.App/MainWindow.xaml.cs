using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MarkdownStudio.App.Preview;
using MarkdownStudio.App.ViewModels;
using MarkdownStudio.Core.Persistence;

namespace MarkdownStudio.App;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly PreviewController _previewController;
    private bool _suppressEditorScrollSync;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;

        _previewController = new PreviewController(PreviewWebView);
        _previewController.TaskCheckboxToggled += _viewModel.OnTaskCheckboxToggled;
        _previewController.LinkActivated += _viewModel.OnPreviewLinkActivated;
        _previewController.PreviewScrolled += OnPreviewScrolled;

        _viewModel.PreviewRenderRequested += (html, mode, resolved, isDark, filePath) =>
            _previewController.Render(html, mode, resolved, isDark, filePath);
        _viewModel.ThemeChanged += isDark => _previewController.SetTheme(isDark);
        _viewModel.ExportPdfHandler = path => _previewController.ExportPdfAsync(path);
        _viewModel.PrintHandler = () => _previewController.Print();
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;

        QuickTablePicker.TableSelected += (rows, cols) => _viewModel.InsertTable(rows, cols);

        ApplySavedWindowPlacement(_viewModel.Settings.Window);
        UpdateWorkspaceColumns(_viewModel.CurrentViewMode);

        Loaded += OnLoaded;
        Closing += OnClosing;
        PreviewDragOver += OnPreviewDragOver;
        Drop += OnDrop;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await _previewController.InitializeAsync();
        _viewModel.RenderNow();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.CurrentViewMode))
        {
            UpdateWorkspaceColumns(_viewModel.CurrentViewMode);
        }
    }

    private void UpdateWorkspaceColumns(ViewMode mode)
    {
        switch (mode)
        {
            case ViewMode.Editor:
                EditorColumn.Width = new GridLength(1, GridUnitType.Star);
                SplitterColumn.Width = new GridLength(0);
                PreviewColumn.Width = new GridLength(0);
                break;

            case ViewMode.Preview:
                EditorColumn.Width = new GridLength(0);
                SplitterColumn.Width = new GridLength(0);
                PreviewColumn.Width = new GridLength(1, GridUnitType.Star);
                break;

            default:
                EditorColumn.Width = new GridLength(1, GridUnitType.Star);
                SplitterColumn.Width = new GridLength(10);
                PreviewColumn.Width = new GridLength(1, GridUnitType.Star);
                break;
        }
    }

    private void OnEditorScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (_suppressEditorScrollSync || !_viewModel.SyncScroll)
        {
            return;
        }

        if (Math.Abs(e.VerticalChange) < 0.01)
        {
            return;
        }

        double max = e.ExtentHeight - e.ViewportHeight;
        double ratio = max <= 0 ? 0 : e.VerticalOffset / max;
        _previewController.ScrollToRatio(ratio);
    }

    private void OnPreviewScrolled(double ratio)
    {
        if (!_viewModel.SyncScroll)
        {
            return;
        }

        ScrollViewer? scrollViewer = FindScrollViewer(EditorTextBox);
        if (scrollViewer is null)
        {
            return;
        }

        double max = Math.Max(0, scrollViewer.ExtentHeight - scrollViewer.ViewportHeight);
        _suppressEditorScrollSync = true;
        try
        {
            scrollViewer.ScrollToVerticalOffset(max * Math.Clamp(ratio, 0.0, 1.0));
        }
        finally
        {
            Dispatcher.BeginInvoke(() => _suppressEditorScrollSync = false);
        }
    }

    private void OnPreviewDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return;
        }

        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            foreach (string file in files.Where(File.Exists))
            {
                await _viewModel.OpenFilePathAsync(file);
            }
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        Rect bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        var placement = new WindowPlacement
        {
            Left = double.IsFinite(bounds.Left) ? bounds.Left : null,
            Top = double.IsFinite(bounds.Top) ? bounds.Top : null,
            Width = double.IsFinite(bounds.Width) && bounds.Width >= MinWidth ? bounds.Width : 1320,
            Height = double.IsFinite(bounds.Height) && bounds.Height >= MinHeight ? bounds.Height : 820,
            IsMaximized = WindowState == WindowState.Maximized,
        };

        // Hot-exit (just like markdownviewer.pages.dev): all open tabs and unsaved text are persisted to session.json.
        _viewModel.SaveSettingsAndSession(placement);
    }

    private void ApplySavedWindowPlacement(WindowPlacement placement)
    {
        if (placement.Width >= MinWidth)
        {
            Width = placement.Width;
        }

        if (placement.Height >= MinHeight)
        {
            Height = placement.Height;
        }

        if (placement.Left is double left &&
            placement.Top is double top &&
            left >= SystemParameters.VirtualScreenLeft &&
            top >= SystemParameters.VirtualScreenTop &&
            left + 200 <= SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth &&
            top + 200 <= SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }

        if (placement.IsMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private static ScrollViewer? FindScrollViewer(DependencyObject root)
    {
        if (root is ScrollViewer sv)
        {
            return sv;
        }

        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            ScrollViewer? found = FindScrollViewer(VisualTreeHelper.GetChild(root, i));
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
