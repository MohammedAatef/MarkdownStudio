using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MarkdownStudio.App.Controls;

/// <summary>
/// Interactive 8x8 quick table dimension selector inspired by markdownviewer.pages.dev.
/// </summary>
public partial class TablePicker : UserControl
{
    private const int GridDimension = 8;
    private readonly Border[,] _cells = new Border[GridDimension, GridDimension];
    private int _selectedRows = 2;
    private int _selectedColumns = 2;

    public TablePicker()
    {
        InitializeComponent();
        BuildCells();
        HighlightCells(2, 2);
    }

    public event Action<int, int>? TableSelected;

    private void BuildCells()
    {
        CellsGrid.Children.Clear();
        for (int r = 0; r < GridDimension; r++)
        {
            for (int c = 0; c < GridDimension; c++)
            {
                int row = r + 1;
                int col = c + 1;
                var cell = new Border
                {
                    Margin = new Thickness(2),
                    CornerRadius = new CornerRadius(3),
                    BorderThickness = new Thickness(1),
                    Cursor = Cursors.Hand,
                };

                cell.MouseEnter += (_, _) => HighlightCells(row, col);
                cell.MouseLeftButtonUp += (_, _) => TableSelected?.Invoke(_selectedRows, _selectedColumns);

                _cells[r, c] = cell;
                CellsGrid.Children.Add(cell);
            }
        }
    }

    private void HighlightCells(int rows, int cols)
    {
        _selectedRows = rows;
        _selectedColumns = cols;
        SizeLabel.Text = $"إدراج جدول: {rows} صف × {cols} عمود";

        var accent = TryFindResource("App.Accent") as Brush ?? Brushes.RoyalBlue;
        var accentSoft = TryFindResource("App.AccentSoft") as Brush ?? Brushes.LightSteelBlue;
        var border = TryFindResource("App.Border") as Brush ?? Brushes.LightGray;
        var surface = TryFindResource("App.SurfaceAlt") as Brush ?? Brushes.WhiteSmoke;

        for (int r = 0; r < GridDimension; r++)
        {
            for (int c = 0; c < GridDimension; c++)
            {
                bool active = r < rows && c < cols;
                Border cell = _cells[r, c];
                cell.Background = active ? accentSoft : surface;
                cell.BorderBrush = active ? accent : border;
            }
        }
    }
}
