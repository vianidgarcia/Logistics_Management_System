using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Logistics_Management_System.UI.Controls;

/// <summary>Barra horizontal de ocupación (0 a 1). Cambia a ámbar cuando supera el 90 %.</summary>
internal sealed class LoadBar : Control
{
    private double _value;

    public LoadBar()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                 ControlStyles.UserPaint, true);
        Height = UiMetrics.LoadBarHeight;
    }

    [Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double Value
    {
        get => _value;
        set
        {
            double clamped = Math.Clamp(value, 0, 1);
            if (clamped == _value) return;
            _value = clamped;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? Theme.Card);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

        Rectangle track = new(0, 0, Width - 1, Height - 1);
        using (GraphicsPath path = Round(track))
        using (SolidBrush back = new(Theme.Track))
            e.Graphics.FillPath(back, path);

        int fillWidth = (int)Math.Round(track.Width * _value);
        if (fillWidth <= 0) return;

        Rectangle fill = new(0, 0, Math.Max(fillWidth, track.Height), track.Height);
        using GraphicsPath fillPath = Round(fill);
        using SolidBrush brush = new(_value > 0.9 ? Theme.Amber : Theme.Primary);
        e.Graphics.FillPath(brush, fillPath);
    }

    private static GraphicsPath Round(Rectangle r)
    {
        int d = r.Height;
        GraphicsPath path = new();
        path.AddArc(r.X, r.Y, d, d, 90, 180);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }
}
