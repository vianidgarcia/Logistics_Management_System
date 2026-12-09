using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;

namespace Logistics_Management_System.UI.Controls;

/// <summary>Una serie de la gráfica: valores Y para cada X, con color, trazo y marcador propios.</summary>
internal sealed class ChartSeries
{
    public required string Name { get; init; }
    public required Color Color { get; init; }
    public required double[] Values { get; init; }
    /// <summary>Línea punteada, para las curvas teóricas.</summary>
    public bool Dashed { get; init; }
    /// <summary>Forma del marcador: 0 círculo, 1 cuadrado, 2 rombo, -1 sin marcador.</summary>
    public int Marker { get; init; }
}

/// <summary>
/// Gráfica de líneas con eje X numérico (tamaño de la muestra), eje Y lineal o logarítmico,
/// leyenda y valores al pasar el cursor. Se dibuja con GDI+ sin librerías externas.
/// </summary>
internal sealed class BenchmarkChart : Control
{
    private static readonly Font TitleFont = new("Segoe UI Semibold", 11f);

    private readonly ToolTip _tip = new() { InitialDelay = 0, ReshowDelay = 0 };
    private readonly System.Collections.Generic.List<(PointF Pos, string Text)> _hotspots = new();
    private string? _lastTip;

    private double[] _xs = Array.Empty<double>();
    private ChartSeries[] _series = Array.Empty<ChartSeries>();

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string ChartTitle { get; set; } = string.Empty;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Subtitle   { get; set; } = string.Empty;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Footnote   { get; set; } = string.Empty;
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string YUnit      { get; set; } = "ms";
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool   LogScale   { get; set; }

    public BenchmarkChart()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        MinimumSize = new Size(UiMetrics.ChartMinWidth, UiMetrics.ChartMinHeight);
    }

    public void SetData(double[] xs, ChartSeries[] series)
    {
        _xs = xs;
        _series = series;
        AccessibleName = ChartTitle;
        AccessibleDescription = Describe();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Resumen textual de los datos, para lectores de pantalla.</summary>
    private string Describe()
    {
        if (_series.Length == 0) return "Sin datos.";
        System.Text.StringBuilder sb = new(ChartTitle + ". ");
        foreach (ChartSeries s in _series)
        {
            sb.Append(s.Name).Append(": ");
            for (int i = 0; i < s.Values.Length; i++)
                sb.Append($"{_xs[i]:N0} registros {s.Values[i]:0.##} {YUnit}; ");
        }
        return sb.ToString();
    }

    // ── Pintado ──────────────────────────────────────────────────────────────

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Card);
        _hotspots.Clear();

        using SolidBrush ink = new(Theme.Ink);
        using SolidBrush muted = new(Theme.Muted);
        g.DrawString(ChartTitle, TitleFont, ink, 0, 0);

        // Subtítulo y nota se ajustan al ancho (hasta 2 líneas) para no salirse del recuadro.
        float subtitleHeight = Subtitle.Length == 0 ? 0 : Math.Min(UiMetrics.ChartCaptionMaxHeight, g.MeasureString(Subtitle, Theme.Small, Width).Height);
        g.DrawString(Subtitle, Theme.Small, muted, new RectangleF(1, 24, Width - 2, 32));
        float footHeight = Footnote.Length == 0 ? 0 : Math.Min(UiMetrics.ChartCaptionMaxHeight, g.MeasureString(Footnote, Theme.Small, Width).Height);

        if (_series.Length == 0 || _xs.Length == 0)
        {
            using StringFormat center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Ejecute las pruebas para ver la gráfica.", Theme.Body, muted,
                         new RectangleF(0, 40, Width, Height - 40), center);
            return;
        }

        float legendBottom = DrawLegend(g, 26 + subtitleHeight);
        RectangleF plot = new(58, legendBottom + 14, Width - 58 - 36, Height - legendBottom - 14 - 46 - footHeight);
        if (plot.Width < 60 || plot.Height < 60) return;

        double yMax = 0, yMin = double.MaxValue;
        foreach (ChartSeries s in _series)
            foreach (double v in s.Values)
            {
                yMax = Math.Max(yMax, v);
                if (v > 0) yMin = Math.Min(yMin, v);
            }
        if (yMax <= 0) yMax = 1;
        if (yMin == double.MaxValue) yMin = yMax / 10;

        double[] yTicks = LogScale ? LogTicks(yMin, yMax, out double lo, out double hi)
                                   : LinearTicks(yMax, out lo, out hi);
        double xMax = _xs[^1];

        float PxX(double x) => plot.X + (float)(x / xMax * plot.Width);
        float PxY(double y)
        {
            if (LogScale)
                return plot.Bottom - (float)((Math.Log10(Math.Max(y, lo)) - Math.Log10(lo)) /
                                              (Math.Log10(hi) - Math.Log10(lo)) * plot.Height);
            return plot.Bottom - (float)((y - lo) / (hi - lo) * plot.Height);
        }

        DrawAxes(g, plot, yTicks, PxX, PxY, xMax);

        foreach (ChartSeries s in _series)
            DrawSeries(g, s, PxX, PxY);

        if (Footnote.Length > 0)
            g.DrawString(Footnote, Theme.Small, muted, new RectangleF(1, Height - footHeight - 2, Width - 2, footHeight + 2));
    }

    private float DrawLegend(Graphics g, float y)
    {
        float x = 0;
        float rowY = y;
        using SolidBrush text = new(Theme.Ink);
        foreach (ChartSeries s in _series)
        {
            SizeF size = g.MeasureString(s.Name, Theme.Small);
            if (x + 34 + size.Width > Width - 4 && x > 0) { x = 0; rowY += 18; }

            using Pen pen = new(s.Color, 2.5f) { DashStyle = s.Dashed ? DashStyle.Dash : DashStyle.Solid };
            g.DrawLine(pen, x, rowY + 9, x + 22, rowY + 9);
            if (s.Marker >= 0) DrawMarker(g, s, new PointF(x + 11, rowY + 9), 4f);
            g.DrawString(s.Name, Theme.Small, text, x + 27, rowY);
            x += 27 + size.Width + 14;
        }
        return rowY + 18;
    }

    private void DrawAxes(Graphics g, RectangleF plot, double[] yTicks, Func<double, float> px, Func<double, float> py, double xMax)
    {
        using Pen grid = new(Theme.Track);
        using Pen axis = new(Theme.BorderStrong);
        using SolidBrush muted = new(Theme.Muted);
        using StringFormat right = new() { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
        using StringFormat center = new() { Alignment = StringAlignment.Center };

        foreach (double t in yTicks)
        {
            float y = py(t);
            g.DrawLine(grid, plot.X, y, plot.Right, y);
            g.DrawString(FormatTick(t), Theme.Small, muted, new RectangleF(0, y - 10, plot.X - 6, 20), right);
        }

        g.DrawLine(axis, plot.X, plot.Bottom, plot.Right, plot.Bottom);
        g.DrawLine(axis, plot.X, plot.Y, plot.X, plot.Bottom);

        foreach (double x in _xs)
        {
            float xp = px(x);
            g.DrawLine(axis, xp, plot.Bottom, xp, plot.Bottom + 4);
            g.DrawString($"{x:N0}", Theme.Small, muted, new RectangleF(xp - 36, plot.Bottom + 6, 72, 18), center);
        }
        g.DrawString("Registros", Theme.SmallBold, muted, new RectangleF(plot.X, plot.Bottom + 24, plot.Width, 18), center);
    }

    private void DrawSeries(Graphics g, ChartSeries s, Func<double, float> px, Func<double, float> py)
    {
        int n = Math.Min(s.Values.Length, _xs.Length);
        if (n == 0) return;

        PointF[] pts = new PointF[n];
        for (int i = 0; i < n; i++)
            pts[i] = new PointF(px(_xs[i]), py(s.Values[i]));

        using Pen pen = new(s.Color, 2.5f)
        {
            DashStyle = s.Dashed ? DashStyle.Dash : DashStyle.Solid,
            LineJoin = LineJoin.Round
        };
        if (n > 1) g.DrawLines(pen, pts);

        for (int i = 0; i < n; i++)
        {
            if (s.Marker >= 0) DrawMarker(g, s, pts[i], 5f);
            _hotspots.Add((pts[i], $"{s.Name}\n{_xs[i]:N0} registros: {s.Values[i]:0.###} {YUnit}"));
        }
    }

    private static void DrawMarker(Graphics g, ChartSeries s, PointF c, float r)
    {
        using SolidBrush fill = new(s.Color);
        using Pen ring = new(Theme.Card, 1.5f);
        switch (s.Marker)
        {
            case 1:
                g.FillRectangle(fill, c.X - r, c.Y - r, r * 2, r * 2);
                g.DrawRectangle(ring, c.X - r, c.Y - r, r * 2, r * 2);
                break;
            case 2:
                PointF[] d = { new(c.X, c.Y - r - 1), new(c.X + r + 1, c.Y), new(c.X, c.Y + r + 1), new(c.X - r - 1, c.Y) };
                g.FillPolygon(fill, d);
                g.DrawPolygon(ring, d);
                break;
            default:
                g.FillEllipse(fill, c.X - r, c.Y - r, r * 2, r * 2);
                g.DrawEllipse(ring, c.X - r, c.Y - r, r * 2, r * 2);
                break;
        }
    }

    // ── Ejes ─────────────────────────────────────────────────────────────────

    private static double[] LinearTicks(double max, out double lo, out double hi)
    {
        double rough = max / 4.0;
        double mag = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        double norm = rough / mag;
        double step = (norm <= 1 ? 1 : norm <= 2 ? 2 : norm <= 5 ? 5 : 10) * mag;

        int count = (int)Math.Ceiling(max / step);
        double[] ticks = new double[count + 1];
        for (int i = 0; i <= count; i++) ticks[i] = i * step;
        lo = 0;
        hi = count * step;
        return ticks;
    }

    private static double[] LogTicks(double min, double max, out double lo, out double hi)
    {
        int e0 = (int)Math.Floor(Math.Log10(min));
        int e1 = (int)Math.Ceiling(Math.Log10(max));
        if (e1 <= e0) e1 = e0 + 1;
        double[] ticks = new double[e1 - e0 + 1];
        for (int i = 0; i < ticks.Length; i++) ticks[i] = Math.Pow(10, e0 + i);
        lo = ticks[0];
        hi = ticks[^1];
        return ticks;
    }

    private static string FormatTick(double v) =>
        v >= 1_000_000 ? (v / 1_000_000).ToString("0.#", CultureInfo.CurrentCulture) + " M"
        : v >= 1000 ? v.ToString("N0", CultureInfo.CurrentCulture)
                  : v >= 10 ? v.ToString("0", CultureInfo.CurrentCulture)
                  : v >= 1 ? v.ToString("0.#", CultureInfo.CurrentCulture)
                  : v.ToString("0.###", CultureInfo.CurrentCulture);

    // ── Valores al pasar el cursor ───────────────────────────────────────────

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        string? hit = null;
        float best = 12f * 12f;
        foreach ((PointF pos, string text) in _hotspots)
        {
            float dx = pos.X - e.X, dy = pos.Y - e.Y;
            float d = dx * dx + dy * dy;
            if (d < best) { best = d; hit = text; }
        }
        if (hit == _lastTip) return;
        _lastTip = hit;
        if (hit is null) _tip.Hide(this);
        else _tip.Show(hit, this, e.X + 14, e.Y + 14, UiMetrics.ChartTipMs);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _lastTip = null;
        _tip.Hide(this);
    }
}
