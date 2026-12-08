namespace Logistics_Management_System.UI.Controls;

/// <summary>Botón del riel lateral: icono + texto, barra ámbar en la página activa y anillo de foco visible.</summary>
internal sealed class NavButton : Button
{
    private bool _active;
    private bool _hover;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public string Glyph { get; set; } = string.Empty;

    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool Active
    {
        get => _active;
        set { _active = value; Invalidate(); }
    }

    public NavButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor    = Cursors.Hand;
        TextAlign = ContentAlignment.MiddleLeft;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true;  Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnGotFocus(EventArgs e)   { Invalidate(); base.OnGotFocus(e); }
    protected override void OnLostFocus(EventArgs e)  { Invalidate(); base.OnLostFocus(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        Color back = _active ? Theme.RailActive : _hover ? Theme.RailHover : Theme.Rail;
        using (SolidBrush b = new(back))
            g.FillRectangle(b, ClientRectangle);

        if (_active)
        {
            using SolidBrush bar = new(Theme.Amber);
            g.FillRectangle(bar, 0, 0, 4, Height);
        }

        const TextFormatFlags centered = TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter |
                                         TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, Glyph, Theme.Icons, new Rectangle(18, 0, 28, Height),
                              _active ? Theme.Amber : Theme.RailMuted, centered);

        TextRenderer.DrawText(g, Text, _active ? Theme.Semibold : Theme.Body,
                              new Rectangle(56, 0, Width - 60, Height), Theme.RailText,
                              TextFormatFlags.VerticalCenter | TextFormatFlags.Left |
                              TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (Focused && ShowFocusCues)
            ControlPaint.DrawFocusRectangle(g, new Rectangle(6, 4, Width - 12, Height - 8), Theme.RailText, back);
    }
}
