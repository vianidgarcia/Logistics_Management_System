
namespace Logistics_Management_System.UI;

// Piezas reutilizables para construir las páginas con el mismo lenguaje visual.
public sealed partial class MainForm
{
    /// <summary>Un solo estilo principal (azul) y uno secundario (contorno) en toda la aplicación.</summary>
    private enum ButtonKind { Primary, Outline }

    private static Button NewButton(string text, ButtonKind kind, int width = UiMetrics.ButtonWidth, int height = UiMetrics.ButtonHeight)
    {
        Button b = new()
        {
            Text = text, Width = width, Height = height, FlatStyle = FlatStyle.Flat,
            UseVisualStyleBackColor = false, Font = Theme.Semibold, Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0), UseMnemonic = true
        };
        b.FlatAppearance.BorderSize = kind == ButtonKind.Outline ? 1 : 0;

        Color back = kind == ButtonKind.Primary ? Theme.Primary : Theme.Card;
        Color hover = kind == ButtonKind.Primary ? Theme.PrimaryHover : Theme.ButtonHover;
        Color fore = kind == ButtonKind.Outline ? Theme.Ink : Color.White;

        void Apply()
        {
            bool on = b.Enabled;
            b.BackColor = on ? back : (kind == ButtonKind.Outline ? Theme.Surface : Theme.DisabledBack);
            b.ForeColor = on ? fore : Theme.DisabledText;
            b.FlatAppearance.MouseOverBackColor = on ? hover : b.BackColor;
            b.FlatAppearance.MouseDownBackColor = on ? hover : b.BackColor;
            b.FlatAppearance.BorderColor = on ? Theme.BorderStrong : Theme.Line;
        }
        b.EnabledChanged += (_, _) => Apply();
        Apply();
        return b;
    }

    /// <summary>Título y bajada de una página.</summary>
    private static TableLayoutPanel NewPageHeader(string title, string lead, Control? action = null)
    {
        TableLayoutPanel p = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        p.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        p.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        FlowLayoutPanel texts = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty
        };
        texts.Controls.Add(new Label
        {
            Text = title, Font = Theme.PageTitle, ForeColor = Theme.Ink, AutoSize = true, Margin = Padding.Empty
        });
        texts.Controls.Add(new Label
        {
            Text = lead, Font = Theme.Body, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(2, 2, 0, 0)
        });
        p.Controls.Add(texts, 0, 0);

        if (action is not null)
        {
            action.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
            action.Margin = new Padding(12, 0, 0, 8);
            p.Controls.Add(action, 1, 0);
        }
        return p;
    }

    /// <summary>
    /// Habilita o deshabilita un botón y deja en su ToolTip la acción (si está activo) o el motivo
    /// por el que no se puede usar (si está deshabilitado).
    /// </summary>
    private void SetAvailability(Control button, bool enabled, string whenEnabled, string whenDisabled)
    {
        button.Enabled = enabled;
        _tips.SetToolTip(button, enabled ? whenEnabled : whenDisabled);
    }

    private static TableLayoutPanel NewPageBody(params RowStyle[] rows)
    {
        TableLayoutPanel t = new()
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = rows.Length + 1, Margin = Padding.Empty
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.PageHeaderHeight)); // encabezado
        foreach (RowStyle r in rows) t.RowStyles.Add(r);
        return t;
    }

    private static Label NewCardTitle(string text) => new()
    {
        Text = text, Font = Theme.CardTitle, ForeColor = Theme.Ink, AutoSize = true, Margin = Padding.Empty
    };

    /// <summary>Campo con etiqueta encima del control, para que escale bien con el DPI.</summary>
    private static Panel Field(string label, Control input, int labelHeight = UiMetrics.FieldLabelHeight)
    {
        Panel p = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 16, 0), Margin = Padding.Empty };
        input.Dock = DockStyle.Top;
        input.Font = Theme.Body;
        // En Dock, el control agregado último queda arriba.
        p.Controls.Add(input);
        p.Controls.Add(new Label
        {
            Text = label, Dock = DockStyle.Top, Height = labelHeight, ForeColor = Theme.Ink,
            Font = Theme.SmallBold, TextAlign = ContentAlignment.BottomLeft, UseMnemonic = true
        });
        return p;
    }

    private static TextBox NewTextBox() => new() { BorderStyle = BorderStyle.FixedSingle };

    private static ComboBox NewCombo() => new() { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Standard };

    private static void StyleGrid(DataGridView g)
    {
        g.ReadOnly = true;
        g.AllowUserToAddRows = false;
        g.AllowUserToDeleteRows = false;
        g.AllowUserToResizeRows = false;
        g.MultiSelect = false;
        g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        g.BackgroundColor = Theme.Card;
        g.BorderStyle = BorderStyle.None;
        g.RowHeadersVisible = false;
        g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        g.GridColor = Theme.Track;
        g.EnableHeadersVisualStyles = false;
        g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        g.ColumnHeadersHeight = UiMetrics.GridRowHeight;
        g.RowTemplate.Height = UiMetrics.GridRowHeight;

        g.DefaultCellStyle.BackColor = Theme.Card;
        g.DefaultCellStyle.ForeColor = Theme.Ink;
        g.DefaultCellStyle.SelectionBackColor = Theme.GridSelection;
        g.DefaultCellStyle.SelectionForeColor = Theme.Ink;
        g.DefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        g.DefaultCellStyle.Font = Theme.Body;
        g.AlternatingRowsDefaultCellStyle.BackColor = Theme.StripeBack;

        g.ColumnHeadersDefaultCellStyle.BackColor = Theme.GridHeader;
        g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Ink;
        g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.GridHeader;
        g.ColumnHeadersDefaultCellStyle.SelectionForeColor = Theme.Ink;
        g.ColumnHeadersDefaultCellStyle.Font = Theme.SmallBold;
        g.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);
        g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
    }

    private static DataGridViewTextBoxColumn Column(string name, string header, float weight,
                                                    bool right = false, Font? font = null, bool sortable = false, int minWidth = UiMetrics.ColumnMinWidth)
    {
        DataGridViewTextBoxColumn c = new()
        {
            Name = name, HeaderText = header, FillWeight = weight, MinimumWidth = minWidth,
            SortMode = sortable ? DataGridViewColumnSortMode.Programmatic : DataGridViewColumnSortMode.NotSortable
        };
        if (right)
        {
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        if (font is not null) c.DefaultCellStyle.Font = font;
        return c;
    }

    /// <summary>Estado vacío superpuesto bajo el encabezado de una grilla.</summary>
    private static Label AttachEmptyState(DataGridView grid, string text)
    {
        Label l = new()
        {
            Text = text, ForeColor = Theme.Muted, BackColor = Theme.Card,
            TextAlign = ContentAlignment.MiddleCenter, Font = Theme.Body
        };
        grid.Controls.Add(l);
        void Place() => l.SetBounds(0, grid.ColumnHeadersHeight, grid.ClientSize.Width,
                                    Math.Max(0, grid.ClientSize.Height - grid.ColumnHeadersHeight));
        grid.Resize += (_, _) => Place();
        grid.ColumnHeadersHeightChanged += (_, _) => Place();
        Place();
        return l;
    }

    /// <summary>Pinta como etiqueta (chip) las celdas de prioridad y estado.</summary>
    private static void PaintChip(DataGridViewCellPaintingEventArgs e, params int[] chipColumns)
    {
        if (e.RowIndex < 0 || Array.IndexOf(chipColumns, e.ColumnIndex) < 0) return;

        e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border |
                              DataGridViewPaintParts.SelectionBackground);
        string text = e.FormattedValue?.ToString() ?? string.Empty;
        if (text.Length > 0 && e.Graphics is not null)
        {
            (Color back, Color fore) = Theme.Chip(text);
            Size size = TextRenderer.MeasureText(e.Graphics, text, Theme.SmallBold);
            Rectangle r = new(e.CellBounds.X + 8, e.CellBounds.Y + (e.CellBounds.Height - 22) / 2,
                              Math.Min(size.Width + 18, e.CellBounds.Width - 12), 22);

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using System.Drawing.Drawing2D.GraphicsPath path = new();
            int d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 90, 180);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
            path.CloseFigure();
            using SolidBrush brush = new(back);
            e.Graphics.FillPath(brush, path);
            TextRenderer.DrawText(e.Graphics, text, Theme.SmallBold, r, fore,
                                  TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                  TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
        }
        e.Handled = true;
    }
}
