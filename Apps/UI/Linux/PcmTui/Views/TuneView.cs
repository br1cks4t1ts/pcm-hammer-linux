using Terminal.Gui;
using PcmTui.Models;

namespace PcmTui.Views;

/// <summary>
/// Right pane — tabbed tune table editor.
/// Arrow keys navigate, Enter edits a cell.
/// </summary>
public class TuneView : FrameView
{
    public event Action<TuneTable, int, int, float>? CellChanged;

    private readonly List<TuneTableGrid> grids  = [];
    private readonly List<string>        names  = [];
    private readonly Label               tabBar;
    private int selectedTab = 0;

    public TuneView()
    {
        Title  = "Tune Tables";
        X      = Pos.Percent(30);
        Y      = 0;
        Width  = Dim.Fill();
        Height = Dim.Fill(1);

        tabBar = new Label
        {
            X           = 0,
            Y           = 0,
            Width       = Dim.Fill(),
            ColorScheme = Colors.Menu,
        };

        var helpLabel = new Label
        {
            Text        = " ↑↓←→ navigate   Enter edit   Tab next table   W write live ",
            X           = 0,
            Y           = Pos.AnchorEnd(2),
            Width       = Dim.Fill(),
            ColorScheme = Colors.Menu,
        };

        Add(tabBar, helpLabel);

        KeyDown += OnKeyDown;
    }

    public void LoadTables(IEnumerable<TuneTable> tables)
    {
        // Remove old grids
        foreach (var g in grids) Remove(g);
        grids.Clear();
        names.Clear();

        foreach (var table in tables)
        {
            var grid = new TuneTableGrid(table)
            {
                X      = 0,
                Y      = 1,
                Width  = Dim.Fill(),
                Height = Dim.Fill(3),
            };
            grid.CellChanged += (t, r, c, v) => CellChanged?.Invoke(t, r, c, v);
            Add(grid);
            grids.Add(grid);
            names.Add(table.Name);
        }

        ShowTab(0);
    }

    private void ShowTab(int idx)
    {
        if (grids.Count == 0) return;
        selectedTab = Math.Clamp(idx, 0, grids.Count - 1);

        for (int i = 0; i < grids.Count; i++)
            grids[i].Visible = (i == selectedTab);

        // Render tab bar: [ VE ]  Spark  AFR
        var bar = string.Join("  ", names.Select((n, i) =>
            i == selectedTab ? $"[{n}]" : $" {n} "));
        tabBar.Text = " " + bar;

        if (grids.Count > 0)
            grids[selectedTab].SetFocus();

        SetNeedsDisplay();
    }

    private void OnKeyDown(View.KeyEventEventArgs e)
    {
        if (e.KeyEvent.Key == Key.Tab)
        {
            ShowTab((selectedTab + 1) % Math.Max(1, grids.Count));
            e.Handled = true;
        }
    }

    public TuneTable? CurrentTable =>
        grids.Count > 0 ? grids[selectedTab].Table : null;
}

/// <summary>
/// A navigable/editable grid for a single TuneTable.
/// </summary>
public class TuneTableGrid : View
{
    public event Action<TuneTable, int, int, float>? CellChanged;

    public TuneTable Table { get; }

    private int selRow;
    private int selCol;

    private const int ColWidth     = 7;
    private const int RowHdrWidth  = 8;
    private const int ColHdrHeight = 1;

    public TuneTableGrid(TuneTable table)
    {
        Table    = table;
        CanFocus = true;
        Width    = Dim.Fill();
        Height   = Dim.Fill();

        KeyDown += OnKeyDown;
    }

    public override void OnDrawContent(Rect viewport)
    {
        base.OnDrawContent(viewport);
        Driver.SetAttribute(GetNormalColor());
        Clear();

        var headerAttr = ColorScheme?.Normal ?? Colors.Menu.Normal;
        var normalAttr = GetNormalColor();
        var focusAttr  = ColorScheme?.Focus  ?? Colors.Base.Focus;

        // Column headers (RPM axis)
        Move(RowHdrWidth, 0);
        Driver.SetAttribute(headerAttr);
        for (int c = 0; c < Table.Cols; c++)
            AddStr($"{Table.RpmAxis[c],ColWidth}");

        // Rows
        for (int r = 0; r < Table.Rows; r++)
        {
            int y = r + ColHdrHeight;

            Move(0, y);
            Driver.SetAttribute(headerAttr);
            AddStr($"{Table.LoadAxis[r],RowHdrWidth - 1} ");

            for (int c = 0; c < Table.Cols; c++)
            {
                bool selected = r == selRow && c == selCol;
                Move(RowHdrWidth + c * ColWidth, y);
                Driver.SetAttribute(selected ? focusAttr : normalAttr);
                AddStr($"{Table.Get(r, c),ColWidth:0.0}");
            }
        }
    }

    private void OnKeyDown(View.KeyEventEventArgs e)
    {
        bool handled = true;

        if      (e.KeyEvent.Key == Key.CursorUp)    selRow = Math.Max(0, selRow - 1);
        else if (e.KeyEvent.Key == Key.CursorDown)  selRow = Math.Min(Table.Rows - 1, selRow + 1);
        else if (e.KeyEvent.Key == Key.CursorLeft)  selCol = Math.Max(0, selCol - 1);
        else if (e.KeyEvent.Key == Key.CursorRight) selCol = Math.Min(Table.Cols - 1, selCol + 1);
        else if (e.KeyEvent.Key == Key.Enter)        EditCell();
        else handled = false;

        if (handled)
        {
            e.Handled = true;
            SetNeedsDisplay();
        }
    }

    private void EditCell()
    {
        float current = Table.Get(selRow, selCol);

        var dialog = new Dialog(
            $"Edit {Table.Name} [{Table.LoadAxis[selRow]} kPa @ {Table.RpmAxis[selCol]} RPM]",
            50, 7);

        var label = new Label
        {
            Text = $"Current: {current:0.00} {Table.Units}\nNew value:",
            X    = 1, Y = 1,
        };

        var input = new TextField($"{current:0.00}")
        {
            X     = 1, Y = 3,
            Width = 20,
        };

        var okBtn     = new Button("OK", is_default: true);
        var cancelBtn = new Button("Cancel");

        okBtn.Clicked += () =>
        {
            if (float.TryParse(input.Text.ToString(), out float newVal))
            {
                Table.Set(selRow, selCol, newVal);
                CellChanged?.Invoke(Table, selRow, selCol, newVal);
            }
            Application.RequestStop();
        };

        cancelBtn.Clicked += () => Application.RequestStop();

        dialog.Add(label, input);
        dialog.AddButton(okBtn);
        dialog.AddButton(cancelBtn);

        Application.Run(dialog);
        SetNeedsDisplay();
    }

    private void AddStr(string s)
    {
        foreach (char c in s) Driver.AddRune((Rune)c);
    }
}
