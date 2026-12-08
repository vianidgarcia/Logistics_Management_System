namespace Logistics_Management_System.UI.Controls;

/// <summary>Superficie blanca con borde fino; agrupa un bloque de trabajo.</summary>
internal sealed class Card : Panel
{
    public Card()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Padding   = new Padding(18, 14, 18, 14);
        Margin    = new Padding(0, 0, 0, 14);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using Pen pen = new(Theme.Line);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
