using NativeUI.Core;
using NativeUI.Layout;
using NativeUI.Media;
using NativeUI.Styling;
using NativeUI.Xaml;

namespace NativeUI.Controls;

/// <summary>
/// Represents a column definition in a <see cref="TableBlock"/>.
/// </summary>
public class TableBlockColumn : BindableObject
{
    /// <summary>
    /// Gets or sets the column width.
    /// </summary>
    public GridLength Width { get; set; } = GridLength.Star(1);
}

/// <summary>
/// Represents a cell inside a <see cref="TableBlockRow"/>.
/// </summary>
[ContentProperty(nameof(Blocks))]
public class TableBlockCell : BindableObject
{
    private readonly List<Block> _blocks = [];

    /// <summary>
    /// Gets or sets the CSS class names applied to this cell.
    /// </summary>
    public StyleClass Class { get; set; } = StyleClass.Empty;

    /// <summary>
    /// Gets or sets the inline style applied to this cell.
    /// </summary>
    public Style? Style { get; set; }

    /// <summary>
    /// Gets or sets the number of columns spanned by this cell.
    /// </summary>
    public int ColumnSpan { get; set; } = 1;

    /// <summary>
    /// Gets or sets the number of rows spanned by this cell.
    /// </summary>
    public int RowSpan { get; set; } = 1;

    /// <summary>
    /// Gets the blocks inside this cell.
    /// </summary>
    public IList<Block> Blocks => _blocks;
}

/// <summary>
/// Represents a row inside a <see cref="TableBlock"/>.
/// </summary>
[ContentProperty(nameof(Cells))]
public class TableBlockRow : BindableObject
{
    private readonly List<TableBlockCell> _cells = [];

    /// <summary>
    /// Gets or sets whether this row is a table header row.
    /// </summary>
    public bool IsHeader { get; set; }

    /// <summary>
    /// Gets the cells in this row.
    /// </summary>
    public IList<TableBlockCell> Cells => _cells;
}

/// <summary>
/// Displays tabular <see cref="TableBlockRow"/> and <see cref="TableBlockCell"/> content.
/// </summary>
[ContentProperty(nameof(Rows))]
public class TableBlock : Block
{
    private readonly List<TableBlockColumn> _columns = [];
    private readonly List<TableBlockRow> _rows = [];

    /// <summary>
    /// Gets the column definitions for this table.
    /// </summary>
    public IList<TableBlockColumn> Columns => _columns;

    /// <summary>
    /// Gets the rows in this table.
    /// </summary>
    public IList<TableBlockRow> Rows => _rows;

    internal override UIElement CreateElement(ISyntaxGrammar? defaultGrammar = null)
    {
        int colCount = _columns.Count;
        if (colCount == 0 && _rows.Count > 0)
        {
            for (int r = 0; r < _rows.Count; r++)
            {
                colCount = Math.Max(colCount, _rows[r].Cells.Count);
            }
        }

        GridLength[] colLengths = new GridLength[colCount];
        for (int c = 0; c < colCount; c++)
        {
            colLengths[c] = c < _columns.Count ? _columns[c].Width : GridLength.Star(1);
        }

        GridLength[] rowLengths = new GridLength[_rows.Count];
        for (int r = 0; r < _rows.Count; r++)
        {
            rowLengths[r] = GridLength.Auto;
        }

        Grid grid = new()
        {
            Class = Class == StyleClass.Empty ? (StyleClass)"md-table" : Class,
            Style = Style,
            Columns = colLengths,
            Rows = rowLengths,
            ColumnSpacing = 0,
            RowSpacing = 0
        };

        for (int r = 0; r < _rows.Count; r++)
        {
            TableBlockRow row = _rows[r];
            for (int c = 0; c < row.Cells.Count; c++)
            {
                TableBlockCell cell = row.Cells[c];
                StackPanel cellPanel = new()
                {
                    Orientation = Orientation.Vertical,
                    Spacing = 4,
                    Class = cell.Class == StyleClass.Empty ? (StyleClass)(row.IsHeader ? "md-th" : "md-td") : cell.Class,
                    Style = cell.Style ?? (row.IsHeader ? new Style { FontWeight = FontWeight.Bold } : null)
                };

                for (int b = 0; b < cell.Blocks.Count; b++)
                {
                    cellPanel.Children.Add(cell.Blocks[b].CreateElement(defaultGrammar));
                }

                Grid.SetRow(cellPanel, r);
                Grid.SetColumn(cellPanel, c);
                if (cell.RowSpan > 1)
                {
                    Grid.SetRowSpan(cellPanel, cell.RowSpan);
                }

                if (cell.ColumnSpan > 1)
                {
                    Grid.SetColumnSpan(cellPanel, cell.ColumnSpan);
                }

                grid.Children.Add(cellPanel);
            }
        }

        return grid;
    }
}
