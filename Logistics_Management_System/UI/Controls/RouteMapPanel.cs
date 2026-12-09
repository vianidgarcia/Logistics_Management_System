using System.Drawing.Drawing2D;
using System.Drawing.Text;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.UI.Controls;

/// <summary>
/// Mapa esquemático de la red logística. La forma del nodo indica su tipo
/// (cuadrado: centro de distribución, rombo: almacén, círculo: punto de entrega)
/// y la ruta óptima se traza sobre las vías con una breve animación.
/// </summary>
internal sealed class RouteMapPanel : Control
{
    private const float NodeRadius = UiMetrics.NodeRadius;

    private static readonly Color RoadColor   = Theme.Road;
    private static readonly Color ClosedColor = Theme.RoadClosed;

    private static readonly Font NameFont = new("Segoe UI Semibold", 9f);
    private static readonly Font IndexFont = new("Segoe UI Semibold", 10f);

    private readonly System.Windows.Forms.Timer _animation = new() { Interval = UiMetrics.RouteAnimationMs };
    private readonly Bitmap _dotTile;
    private WeightedGraph? _graph;
    private PointF? _preview;
    private LogisticsNodeType _previewType = LogisticsNodeType.DeliveryPoint;
    private bool _pickMode;
    private RoadSegment[] _closed = Array.Empty<RoadSegment>();
    private int[] _path = Array.Empty<int>();
    private int _origin = -1;
    private int _destination = -1;
    private float _progress = 1f;

    public RouteMapPanel()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;

        _dotTile = new Bitmap(24, 24);
        using (Graphics g = Graphics.FromImage(_dotTile))
        using (SolidBrush b = new(Theme.MapDot))
        {
            g.Clear(Theme.Card);
            g.FillRectangle(b, 11, 11, 2, 2);
        }

        _animation.Tick += (_, _) =>
        {
            _progress = Math.Min(1f, _progress + 0.05f);
            if (_progress >= 1f) _animation.Stop();
            Invalidate();
        };
    }

    /// <summary>Se pidió colocar un punto con un clic: posición normalizada, de 0 a 1 en cada eje.</summary>
    public event EventHandler<PointF>? PositionPicked;

    /// <summary>Red a dibujar; cada nodo trae su posición en el mapa, de 0 a 1.</summary>
    public void SetGraph(WeightedGraph graph)
    {
        _graph = graph;
        Invalidate();
    }

    /// <summary>Con el modo activo, un clic en el mapa elige la posición de un punto nuevo.</summary>
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public bool PickMode
    {
        get => _pickMode;
        set
        {
            _pickMode = value;
            Cursor = value ? Cursors.Cross : Cursors.Default;
            Invalidate();
        }
    }

    /// <summary>Marca provisional del punto que se va a agregar (posición de 0 a 1); <c>null</c> la quita.</summary>
    public void SetPreview(PointF? position, LogisticsNodeType type)
    {
        _preview = position;
        _previewType = type;
        Invalidate();
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (!_pickMode || _graph is null || e.Button != MouseButtons.Left) return;

        RectangleF area = MapArea();
        float x = Math.Clamp((e.X - area.X) / area.Width, 0f, 1f);
        float y = Math.Clamp((e.Y - area.Y) / area.Height, 0f, 1f);
        PositionPicked?.Invoke(this, new PointF(x, y));
    }

    /// <summary>Tramos cerrados: se dibujan punteados en rojo entre sus extremos.</summary>
    public void SetClosedRoads(RoadSegment[] closed)
    {
        _closed = closed;
        Invalidate();
    }

    /// <summary>Resalta una ruta. Con animación solo si el sistema la permite.</summary>
    public void ShowRoute(int[] path, int origin, int destination)
    {
        _path        = path;
        _origin      = origin;
        _destination = destination;
        _progress    = SystemInformation.UIEffectsEnabled && path.Length > 1 ? 0f : 1f;
        if (_progress < 1f) _animation.Start();
        Invalidate();
    }

    public void ClearRoute()
    {
        _animation.Stop();
        _path = Array.Empty<int>();
        _origin = _destination = -1;
        _progress = 1f;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _animation.Dispose();
            _dotTile.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode     = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

        using (TextureBrush tile = new(_dotTile))
            g.FillRectangle(tile, ClientRectangle);

        if (_graph is null || Width < 200 || Height < 200)
            return;

        PointF[] pts = ComputePoints();

        // Zonas ocupadas (nodos y nombres) que las etiquetas de distancia deben esquivar.
        List<RectangleF> occupied = new();
        RectangleF[] nameBoxes = new RectangleF[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            float r = NodeRadius * (_graph.GetNode(i).NodeType == LogisticsNodeType.Warehouse ? 1.25f : 1f) + 5f;
            occupied.Add(new RectangleF(pts[i].X - r, pts[i].Y - r, r * 2, r * 2));
            nameBoxes[i] = NameBox(g, pts, i);
            occupied.Add(nameBoxes[i]);
        }

        // Las marcas Origen/Destino reservan su lugar antes que las etiquetas de distancia, que las esquivan.
        RectangleF?[] tags = ReserveTags(g, pts, occupied);

        // Orden de dibujo: vías, ruta, etiquetas de distancia, nodos y, al final, nombres.
        DrawBaseEdges(g, pts);
        DrawClosedEdges(g, pts, occupied);
        DrawRoute(g, pts);
        DrawWeightPills(g, pts, occupied);
        DrawNodes(g, pts, tags);
        DrawNodeNames(g, nameBoxes);
        DrawPreview(g);
        DrawLegend(g);
    }

    /// <summary>Zona del lienzo donde caben las posiciones normalizadas, con márgenes para nombres y leyenda.</summary>
    private RectangleF MapArea()
    {
        const float left = UiMetrics.MapMarginLeft, right = UiMetrics.MapMarginRight, top = UiMetrics.MapMarginTop, bottom = UiMetrics.MapMarginBottom;
        return new RectangleF(left, top, Math.Max(10, Width - left - right), Math.Max(10, Height - top - bottom));
    }

    /// <summary>Escala las posiciones normalizadas de los nodos al lienzo.</summary>
    private PointF[] ComputePoints()
    {
        int n = _graph!.VertexCount;
        RectangleF area = MapArea();
        PointF[] pts = new PointF[n];

        for (int i = 0; i < n; i++)
        {
            LogisticsNode node = _graph.GetNode(i);
            pts[i] = new PointF(area.X + (float)node.MapX * area.Width, area.Y + (float)node.MapY * area.Height);
        }
        return pts;
    }

    /// <summary>Contorno punteado del punto que se está por agregar y, en modo clic, una indicación.</summary>
    private void DrawPreview(Graphics g)
    {
        RectangleF area = MapArea();
        if (_preview is { } p)
        {
            PointF c = new(area.X + p.X * area.Width, area.Y + p.Y * area.Height);
            using GraphicsPath shape = NodeShape(_previewType, c, NodeRadius);
            using Pen pen = new(Theme.Primary, 2.5f) { DashStyle = DashStyle.Dash };
            g.DrawPath(pen, shape);
        }
        if (_pickMode)
        {
            using SolidBrush hint = new(Theme.Primary);
            g.DrawString("Haga clic en el mapa para colocar el punto", Theme.SmallBold, hint, 20, 4);
        }
    }

    /// <summary>Indica si el sentido from → to forma parte de la ruta (en tramos bidireccionales, en cualquier sentido).</summary>
    private bool IsRouteEdge(int from, int to, bool bidirectional)
    {
        for (int k = 0; k + 1 < _path.Length; k++)
        {
            if (_path[k] == from && _path[k + 1] == to) return true;
            if (bidirectional && _path[k] == to && _path[k + 1] == from) return true;
        }
        return false;
    }

    /// <summary>Extremos de una vía, recortados para no pisar los nodos.</summary>
    private static (PointF Start, PointF End) Trim(PointF a, PointF b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return (a, b);
        float ux = dx / len, uy = dy / len;
        float cut = NodeRadius + 2f;
        return (new PointF(a.X + ux * cut, a.Y + uy * cut), new PointF(b.X - ux * cut, b.Y - uy * cut));
    }

    /// <summary>Línea sin flecha para tramos de doble sentido y flecha para las calles de un solo sentido.</summary>
    private void DrawBaseEdges(Graphics g, PointF[] pts)
    {
        using Pen pen = new(RoadColor, UiMetrics.RoadWidth);
        using SolidBrush head = new(RoadColor);

        for (int i = 0; i < pts.Length; i++)
            for (RoadEdge? edge = _graph!.GetAdjacencyHead(i); edge is not null; edge = edge.Next)
            {
                if (edge.IsBidirectional && i > edge.Destination) continue;   // un solo trazo por tramo

                var (s, t) = Trim(pts[i], pts[edge.Destination]);
                g.DrawLine(pen, s, t);
                if (!edge.IsBidirectional) DrawArrowHead(g, head, s, t, 11f);
            }
    }

    /// <summary>Tramos cerrados: línea punteada roja con la etiqueta «cerrado».</summary>
    private void DrawClosedEdges(Graphics g, PointF[] pts, List<RectangleF> occupied)
    {
        using Pen pen = new(ClosedColor, 2f) { DashStyle = DashStyle.Dash };
        foreach (RoadSegment road in _closed)
        {
            var (s, t) = Trim(pts[road.From], pts[road.To]);
            g.DrawLine(pen, s, t);
            DrawPill(g, pts[road.From], pts[road.To], "cerrado", occupied, closed: true, onRoute: false);
        }
    }

    private void DrawRoute(Graphics g, PointF[] pts)
    {
        if (_path.Length < 2) return;

        // Largo total para repartir la animación entre tramos.
        float total = 0f;
        for (int k = 0; k + 1 < _path.Length; k++)
        {
            var (s, t) = Trim(pts[_path[k]], pts[_path[k + 1]]);
            total += Distance(s, t);
        }

        float drawn = total * _progress, consumed = 0f;
        using Pen pen = new(Theme.Primary, 5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        // Un vehículo que ya salió conserva su ruta aunque un tramo se cierre: ese segmento va punteado en rojo.
        using Pen closedPen = new(ClosedColor, 4f) { DashStyle = DashStyle.Dash };

        for (int k = 0; k + 1 < _path.Length && consumed < drawn; k++)
        {
            var (s, t) = Trim(pts[_path[k]], pts[_path[k + 1]]);
            float seg = Distance(s, t);
            Pen leg = IsClosedLeg(_path[k], _path[k + 1]) ? closedPen : pen;
            if (drawn - consumed >= seg)
            {
                g.DrawLine(leg, s, t);
            }
            else
            {
                float f = (drawn - consumed) / seg;
                g.DrawLine(leg, s, new PointF(s.X + (t.X - s.X) * f, s.Y + (t.Y - s.Y) * f));
            }
            consumed += seg;
        }
    }

    /// <summary>Indica si el tramo de la ruta entre dos nodos consecutivos está cerrado ahora.</summary>
    private bool IsClosedLeg(int from, int to)
    {
        foreach (RoadSegment road in _closed)
            if (road.Connects(from, to)) return true;
        return false;
    }

    private static float Distance(PointF a, PointF b) =>
        MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    private static void DrawArrowHead(Graphics g, Brush brush, PointF s, PointF t, float size = 9f)
    {
        float dx = t.X - s.X, dy = t.Y - s.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return;
        float ux = dx / len, uy = dy / len;
        PointF back = new(t.X - ux * size, t.Y - uy * size);
        PointF[] tri =
        {
            t,
            new(back.X - uy * size * 0.5f, back.Y + ux * size * 0.5f),
            new(back.X + uy * size * 0.5f, back.Y - ux * size * 0.5f)
        };
        g.FillPolygon(brush, tri);
    }

    /// <summary>
    /// Etiquetas de distancia: cada una va en el punto medio de su vía, desplazada en perpendicular unos píxeles.
    /// Si choca con un nodo, un nombre u otra etiqueta se prueba del otro lado y más lejos, hasta que no se encime.
    /// </summary>
    private void DrawWeightPills(Graphics g, PointF[] pts, List<RectangleF> occupied)
    {
        for (int i = 0; i < pts.Length; i++)
            for (RoadEdge? edge = _graph!.GetAdjacencyHead(i); edge is not null; edge = edge.Next)
            {
                if (edge.IsBidirectional && i > edge.Destination) continue;

                bool onRoute = IsRouteEdge(i, edge.Destination, edge.IsBidirectional) && _progress >= 1f;
                DrawPill(g, pts[i], pts[edge.Destination], $"{edge.Weight:0.#} km", occupied, closed: false, onRoute);
            }
    }

    private static readonly float[] PillOffsets = { 13f, -13f, 24f, -24f, 36f, -36f, 46f, 58f };
    private static readonly float[] PillSlides  = { 0.5f, 0.38f, 0.62f };

    private void DrawPill(Graphics g, PointF a, PointF b, string label, List<RectangleF> occupied, bool closed, bool onRoute)
    {
        SizeF size = g.MeasureString(label, Theme.SmallBold);
        float w = size.Width + 8f, h = 19f;

        float dx = b.X - a.X, dy = b.Y - a.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return;
        float nx = -dy / len, ny = dx / len;   // normal unitaria
        // Las etiquetas prefieren el lado izquierdo (vías verticales, para no tapar los nombres) o el de arriba.
        if (nx > 0.3f || (MathF.Abs(nx) <= 0.3f && ny > 0f)) { nx = -nx; ny = -ny; }

        RectangleF chosen = default;
        bool found = false;
        foreach (float slide in PillSlides)
        {
            foreach (float off in PillOffsets)
            {
                float cx = a.X + dx * slide + nx * off, cy = a.Y + dy * slide + ny * off;
                RectangleF r = new(cx - w / 2f, cy - h / 2f, w, h);
                bool clear = true;
                foreach (RectangleF o in occupied)
                    if (r.IntersectsWith(o)) { clear = false; break; }
                if (!clear) continue;
                chosen = r;
                found = true;
                break;
            }
            if (found) break;
        }
        if (!found)
        {
            float cx = a.X + dx * 0.5f + nx * PillOffsets[0], cy = a.Y + dy * 0.5f + ny * PillOffsets[0];
            chosen = new RectangleF(cx - w / 2f, cy - h / 2f, w, h);
        }
        RectangleF reserved = chosen;
        reserved.Inflate(2, 1);
        occupied.Add(reserved);

        using StringFormat center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using GraphicsPath pill = RoundedRect(chosen, 9);
        Color accent = closed ? ClosedColor : onRoute ? Theme.Primary : RoadColor;
        using SolidBrush fill = new(onRoute && !closed ? Theme.Primary : Theme.Card);
        using Pen border = new(accent);
        using SolidBrush text = new(onRoute && !closed ? Color.White : closed ? ClosedColor : Theme.Muted);
        g.FillPath(fill, pill);
        g.DrawPath(border, pill);
        g.DrawString(label, Theme.SmallBold, text, chosen, center);
    }

    private void DrawNodes(Graphics g, PointF[] pts, RectangleF?[] tags)
    {
        using StringFormat center = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

        for (int i = 0; i < pts.Length; i++)
        {
            LogisticsNode node = _graph!.GetNode(i);
            bool reached = IsNodeReached(i, pts);
            PointF c = pts[i];

            using GraphicsPath shape = NodeShape(node.NodeType, c, NodeRadius);
            using SolidBrush fill = new(reached ? Theme.Primary : Theme.Card);
            using Pen border = new(reached ? Theme.Primary : Theme.Rail, 2.5f);
            g.FillPath(fill, shape);
            g.DrawPath(border, shape);

            using SolidBrush idx = new(reached ? Color.White : Theme.Rail);
            g.DrawString(i.ToString(), IndexFont, idx, new RectangleF(c.X - 20, c.Y - 12, 40, 24), center);

            if (_path.Length > 0 && _progress >= 1f)
            {
                int order = Array.IndexOf(_path, i);
                if (order >= 0) DrawStopNumber(g, order + 1, new PointF(c.X + NodeRadius * 0.9f, c.Y - NodeRadius * 0.9f));
                if (tags[i] is { } tagBox)
                    DrawTag(g, i == _origin ? "Origen" : "Destino", tagBox);
            }
        }
    }

    /// <summary>Número de la parada (1, 2, 3…) en el orden en que la ruta pasa por el nodo.</summary>
    private static void DrawStopNumber(Graphics g, int number, PointF center)
    {
        using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        RectangleF r = new(center.X - 9, center.Y - 9, 18, 18);
        using SolidBrush fill = new(Theme.Amber);
        using Pen border = new(Theme.Ink, 1.5f);
        using SolidBrush ink = new(Theme.Ink);
        g.FillEllipse(fill, r);
        g.DrawEllipse(border, r);
        g.DrawString(number.ToString(), Theme.SmallBold, ink, r, sf);
    }

    /// <summary>Recuadro del nombre, debajo del nodo.</summary>
    private RectangleF NameBox(Graphics g, PointF[] pts, int i)
    {
        LogisticsNode node = _graph!.GetNode(i);
        SizeF size = g.MeasureString(node.Name, NameFont);
        float w = size.Width + 6, h = 20;
        float below = node.NodeType == LogisticsNodeType.Warehouse ? NodeRadius * 1.25f : NodeRadius;
        return new RectangleF(pts[i].X - w / 2f, pts[i].Y + below + 3, w, h);
    }

    /// <summary>Nombres con un halo del color del lienzo para que ninguna vía los cruce visualmente.</summary>
    private void DrawNodeNames(Graphics g, RectangleF[] boxes)
    {
        using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using SolidBrush halo = new(Theme.Card);
        using SolidBrush ink = new(Theme.Ink);

        for (int i = 0; i < boxes.Length; i++)
        {
            g.FillRectangle(halo, boxes[i]);
            g.DrawString(_graph!.GetNode(i).Name, NameFont, ink, boxes[i], sf);
        }
    }

    private bool IsNodeReached(int node, PointF[] pts)
    {
        if (_path.Length == 0) return false;
        if (_progress >= 1f) return Array.IndexOf(_path, node) >= 0;
        if (node == _path[0]) return true;

        float total = 0f, upTo = 0f;
        int idx = Array.IndexOf(_path, node);
        for (int k = 0; k + 1 < _path.Length; k++)
        {
            var (s, t) = Trim(pts[_path[k]], pts[_path[k + 1]]);
            float seg = Distance(s, t);
            total += seg;
            if (idx > k) upTo += seg;
        }
        return idx >= 0 && total * _progress >= upTo;
    }

    /// <summary>
    /// Reserva el lugar de las marcas «Origen» y «Destino» con la misma lógica de las etiquetas de distancia:
    /// prueba posiciones alrededor del nodo (a la izquierda en los puntos de entrega, arriba en los demás) y toma
    /// la primera que no se encime con nodos, nombres, números de parada ni otra marca. Reserva también los números
    /// de parada. Complejidad: O(k · z) con k candidatos y z zonas ocupadas.
    /// </summary>
    private RectangleF?[] ReserveTags(Graphics g, PointF[] pts, List<RectangleF> occupied)
    {
        RectangleF?[] boxes = new RectangleF?[pts.Length];
        if (_path.Length == 0 || _progress < 1f || _origin == _destination) return boxes;

        foreach (int node in _path)   // la insignia del número de parada también ocupa lugar
            occupied.Add(new RectangleF(pts[node].X + NodeRadius * 0.9f - 10, pts[node].Y - NodeRadius * 0.9f - 10, 20, 20));

        foreach (int i in new[] { _origin, _destination })
        {
            if (i < 0 || i >= pts.Length) continue;
            LogisticsNode node = _graph!.GetNode(i);
            string text = i == _origin ? "Origen" : "Destino";
            SizeF size = g.MeasureString(text, Theme.SmallBold);
            float w = size.Width + 16f, h = 20f;
            float r = NodeRadius * (node.NodeType == LogisticsNodeType.Warehouse ? 1.25f : 1f);
            float side = r + 8f + w / 2f;
            PointF c = pts[i];

            PointF[] offsets = node.NodeType == LogisticsNodeType.DeliveryPoint
                ? new PointF[] { new(-side, 0), new(0, -(r + 16)), new(0, r + 16), new(-side, -24), new(-side, 24), new(-side - 36, 0) }
                : new PointF[] { new(0, -(r + 16)), new(-side, 0), new(side, 0), new(0, r + 46), new(-side, -24), new(side, -24) };

            RectangleF chosen = default;
            bool found = false;
            foreach (PointF o in offsets)
            {
                RectangleF candidate = new(c.X + o.X - w / 2f, c.Y + o.Y - h / 2f, w, h);
                bool clear = true;
                foreach (RectangleF used in occupied)
                    if (candidate.IntersectsWith(used)) { clear = false; break; }
                if (!clear) continue;
                chosen = candidate;
                found = true;
                break;
            }
            if (!found)
                chosen = new RectangleF(c.X + offsets[0].X - w / 2f, c.Y + offsets[0].Y - h / 2f, w, h);

            boxes[i] = chosen;
            RectangleF reserved = chosen;
            reserved.Inflate(2, 1);
            occupied.Add(reserved);
        }
        return boxes;
    }

    private static void DrawTag(Graphics g, string text, RectangleF r)
    {
        using StringFormat sf = new() { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using GraphicsPath pill = RoundedRect(r, 10);
        using SolidBrush fill = new(Theme.Amber);
        using SolidBrush ink = new(Theme.Ink);
        g.FillPath(fill, pill);
        g.DrawString(text, Theme.SmallBold, ink, r, sf);
    }

    private void DrawLegend(Graphics g)
    {
        float y = Height - 38f;
        float x = 20f;
        LogisticsNodeType[] types =
        {
            LogisticsNodeType.DistributionCenter, LogisticsNodeType.Warehouse, LogisticsNodeType.DeliveryPoint
        };

        foreach (LogisticsNodeType t in types)
        {
            using GraphicsPath shape = NodeShape(t, new PointF(x + 8, y), 7f);
            using Pen pen = new(Theme.Rail, 2f);
            g.DrawPath(pen, shape);

            string label = Theme.NodeTypeText(t);
            using SolidBrush text = new(Theme.Muted);
            g.DrawString(label, Theme.Small, text, x + 22, y - 9);
            x += 22 + g.MeasureString(label, Theme.Small).Width + 22;
        }

        const string note = "Línea: doble sentido  ·  Flecha: un sentido  ·  Punteada: tramo cerrado";
        using SolidBrush noteBrush = new(Theme.Muted);
        g.DrawString(note, Theme.Small, noteBrush, 20, Height - 22f);
    }

    private static GraphicsPath NodeShape(LogisticsNodeType type, PointF c, float r)
    {
        GraphicsPath path = new();
        switch (type)
        {
            case LogisticsNodeType.DistributionCenter:
                path.AddPath(RoundedRect(new RectangleF(c.X - r, c.Y - r, r * 2, r * 2), r * 0.3f), false);
                break;
            case LogisticsNodeType.Warehouse:
                float d = r * 1.25f;
                path.AddPolygon(new[]
                {
                    new PointF(c.X, c.Y - d), new PointF(c.X + d, c.Y),
                    new PointF(c.X, c.Y + d), new PointF(c.X - d, c.Y)
                });
                break;
            default:
                path.AddEllipse(c.X - r, c.Y - r, r * 2, r * 2);
                break;
        }
        return path;
    }

    private static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        GraphicsPath p = new();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
