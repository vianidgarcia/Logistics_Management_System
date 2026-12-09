using System.Globalization;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.UI.Controls;

namespace Logistics_Management_System.UI;

// Página 2: ruta más corta sobre el mapa de la red, y cierre y reapertura de tramos.
public sealed partial class MainForm
{
    private ComboBox _cmbOrigin      = null!;
    private ComboBox _cmbDestination = null!;
    private Button   _btnCalculate   = null!;
    private Button   _btnSwap        = null!;
    private RouteMapPanel _map       = null!;
    private Label    _lblRouteHint   = null!;
    private Label    _lblRouteTotal  = null!;
    private Label    _lblRouteCaption = null!;
    private TableLayoutPanel _steps  = null!;
    private Button   _btnViewMap     = null!;
    private Button   _btnViewTrace   = null!;
    private DataGridView _dgvTrace   = null!;
    private Label    _lblTraceEmpty  = null!;
    private Control  _traceView      = null!;
    private ComboBox _cmbActiveRoute = null!;
    private ComboBox _cmbRoad        = null!;
    private Button   _btnCloseRoad   = null!;
    private Button   _btnRemoveRoad  = null!;
    private ComboBox _cmbEdgeFrom    = null!;
    private ComboBox _cmbEdgeTo      = null!;
    private TextBox  _txtEdgeWeight  = null!;
    private CheckBox _chkTwoWay      = null!;
    private FlowLayoutPanel _closedList = null!;
    private RoadSegment[] _roadChoices = Array.Empty<RoadSegment>();
    private string[] _activeRouteVehicles = Array.Empty<string>();
    private Label    _lblClosedRouteNote = null!;
    private TextBox  _txtVertexName  = null!;
    private ComboBox _cmbVertexType  = null!;
    private TextBox  _txtVertexX     = null!;
    private TextBox  _txtVertexY     = null!;
    private Button   _btnPickOnMap   = null!;

    /// <summary>Verdadero mientras se recargan los combos de nodos, para que no borren la ruta mostrada.</summary>
    private bool _loadingCombos;

    /// <summary>Vehículo cuya ruta activa se muestra en el mapa (null si se muestra otra cosa).</summary>
    private string? _shownActiveVehicle;

    /// <summary>NodeId de cada elemento de los combos de origen y destino (agrupados por tipo de nodo).</summary>
    private int[] _nodeOrder = Array.Empty<int>();

    /// <summary>Origen y destino de la ruta calculada que se muestra (-1 si no hay), para recalcularla al cerrar o reabrir tramos.</summary>
    private int _shownSource = -1, _shownDestination = -1;

    

    private Control BuildRoutingPage()
    {
        Panel page = new();
        TableLayoutPanel body = NewPageBody(new RowStyle(SizeType.Absolute, UiMetrics.RouteHeaderRowHeight), new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(NewPageHeader("Rutas", "Calcule el camino más corto entre dos puntos de la red."), 0, 0);
        body.Controls.Add(BuildRouteSelector(), 0, 1);

        // Mapa y tramos a la izquierda; hoja de ruta a la derecha
        TableLayoutPanel split = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.RouteDetailWidth));

        TableLayoutPanel left = new()
        {
            Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = new Padding(0, 0, 14, 0)
        };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RouteFormHeight));
        left.Controls.Add(BuildMapCard(), 0, 0);
        left.Controls.Add(BuildRoadCard(), 0, 1);

        split.Controls.Add(left, 0, 0);
        split.Controls.Add(BuildRouteDetail(), 1, 0);

        body.Controls.Add(split, 0, 2);
        page.Controls.Add(body);
        return page;
    }

    /// <summary>Tarjeta izquierda: alterna entre el mapa de la red y la traza paso a paso de Dijkstra.</summary>
    private Control BuildMapCard()
    {
        Card card = new() { Dock = DockStyle.Fill, Padding = Padding.Empty, Margin = new Padding(0, 0, 0, 12) };

        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RouteViewHeaderHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.AutoSize));   // aviso de tramo cerrado bajo el mapa

        TableLayoutPanel head = new()
        {
            Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty,
            Padding = new Padding(14, 8, 14, 0)
        };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.MapToggleWidth));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.TraceToggleSlotWidth));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.ActiveRouteComboWidth));
        _btnViewMap   = NewButton("Mapa", ButtonKind.Outline, UiMetrics.MapToggleWidth, UiMetrics.ToggleHeight);
        _btnViewTrace = NewButton("Traza de Dijkstra", ButtonKind.Outline, UiMetrics.TraceToggleWidth, UiMetrics.ToggleHeight);
        foreach (Button b in new[] { _btnViewMap, _btnViewTrace }) { b.Margin = Padding.Empty; b.Anchor = AnchorStyles.Left; }
        _btnViewMap.Click   += (_, _) => SetRouteView(trace: false);
        _btnViewTrace.Click += (_, _) => SetRouteView(trace: true);
        _tips.SetToolTip(_btnViewTrace, "Muestra cómo el algoritmo fija un nodo por paso y actualiza las distancias.");
        head.Controls.Add(_btnViewMap, 0, 0);
        head.Controls.Add(_btnViewTrace, 1, 0);

        _cmbActiveRoute = NewCombo();
        _cmbActiveRoute.AccessibleName = "Resaltar la ruta activa de un vehículo";
        _cmbActiveRoute.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbActiveRoute.Margin = Padding.Empty;
        _cmbActiveRoute.SelectedIndexChanged += CmbActiveRoute_Changed;
        head.Controls.Add(_cmbActiveRoute, 3, 0);
        HookDisabledTips(head);
        t.Controls.Add(head, 0, 0);

        _map = new RouteMapPanel { Dock = DockStyle.Fill, AccessibleName = "Mapa de la red logística" };
        _map.SetGraph(_service.LogisticsGraph);
        _map.PositionPicked += (_, position) =>
        {
            _txtVertexX.Text = PercentOf(position.X);
            _txtVertexY.Text = PercentOf(position.Y);
        };
        _traceView = BuildTraceView();

        Panel host = new() { Dock = DockStyle.Fill };
        host.Controls.Add(_traceView);
        host.Controls.Add(_map);
        t.Controls.Add(host, 0, 1);

        _lblClosedRouteNote = new Label
        {
            AutoSize = true, Visible = false, Font = Theme.SmallBold, ForeColor = Theme.Danger,
            Margin = new Padding(14, 2, 14, 8), AccessibleRole = AccessibleRole.Alert
        };
        t.SizeChanged += (_, _) => _lblClosedRouteNote.MaximumSize = new Size(Math.Max(UiMetrics.RouteNoteMinWidth, t.ClientSize.Width - UiMetrics.RouteNoteInset), 0);
        t.Controls.Add(_lblClosedRouteNote, 0, 2);
        card.Controls.Add(t);
        RefreshActiveRouteCombo();
        return card;
    }

    private Control BuildTraceView()
    {
        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty, Padding = new Padding(14, 0, 14, 8) };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.TraceNoteHeight));

        _dgvTrace = new DataGridView { Dock = DockStyle.Fill };
        StyleGrid(_dgvTrace);
        _dgvTrace.Columns.Add(Column("ColStep",   "Paso", UiMetrics.TraceStepColumnWeight, right: true, minWidth: UiMetrics.TraceStepColumnMinWidth));
        _dgvTrace.Columns.Add(Column("ColVertex", "Se fija", UiMetrics.TraceVertexColumnWeight, minWidth: UiMetrics.TraceVertexColumnMinWidth));
        SyncTraceColumns();
        _dgvTrace.CellFormatting += DgvTrace_CellFormatting;
        _lblTraceEmpty = AttachEmptyState(_dgvTrace, "Calcule una ruta para ver, paso a paso,\r\ncómo Dijkstra fija cada nodo.");
        t.Controls.Add(_dgvTrace, 0, 0);

        t.Controls.Add(new Label
        {
            Text = "d(n): distancia mínima conocida hasta el nodo n, en km. ∞ = aún sin camino.\r\n" +
                   "Resaltado: la distancia mejoró en ese paso. En negrita: el nodo que queda fijado.",
            Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = Theme.Small, AutoSize = false
        }, 0, 1);
        return t;
    }

    /// <summary>Deja una columna d(i) por cada vértice del grafo (agrega las que falten).</summary>
    private void SyncTraceColumns()
    {
        int n = _service.LogisticsGraph.VertexCount;
        for (int i = _dgvTrace.Columns.Count - 2; i < n; i++)
            _dgvTrace.Columns.Add(Column($"ColD{i}", $"d({i})", UiMetrics.TraceDistanceColumnWeight, right: true, minWidth: UiMetrics.TraceDistanceColumnMinWidth));
    }

    /// <summary>Llena la tabla con la traza de Dijkstra desde el origen indicado.</summary>
    private void FillTrace(int source)
    {
        DijkstraRouter.DijkstraTraceStep[] steps = _service.GetDijkstraTrace(source);
        _dgvTrace.Rows.Clear();

        foreach (DijkstraRouter.DijkstraTraceStep step in steps)
        {
            object[] cells = new object[2 + step.DistancesAfter.Length];
            cells[0] = step.StepNumber;
            cells[1] = $"{_service.LogisticsGraph.GetNode(step.Vertex).Name} ({step.Vertex})";
            for (int i = 0; i < step.DistancesAfter.Length; i++)
                cells[2 + i] = step.DistancesAfter[i] == double.MaxValue ? "∞" : $"{step.DistancesAfter[i]:0.#}";

            int row = _dgvTrace.Rows.Add(cells);
            _dgvTrace.Rows[row].Tag = step;
        }
        _lblTraceEmpty.Visible = steps.Length == 0;
    }

    private void ClearTrace()
    {
        if (_dgvTrace is null) return;
        _dgvTrace.Rows.Clear();
        _lblTraceEmpty.Visible = true;
    }

    private void DgvTrace_CellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || e.ColumnIndex < 2) return;
        if (_dgvTrace.Rows[e.RowIndex].Tag is not DijkstraRouter.DijkstraTraceStep step) return;

        int vertex = e.ColumnIndex - 2;
        if (Array.IndexOf(step.RelaxedVertices, vertex) >= 0)
        {
            e.CellStyle!.BackColor = Theme.ExpressBack;
            e.CellStyle.ForeColor  = Theme.ExpressText;
            e.CellStyle.SelectionBackColor = e.CellStyle.BackColor;
            e.CellStyle.SelectionForeColor = e.CellStyle.ForeColor;
        }
        if (vertex == step.Vertex)
            e.CellStyle!.Font = Theme.Semibold;
    }

    /// <summary>Alterna entre mapa y traza por orden de apilado (ver nota en SetResultsView).</summary>
    private void SetRouteView(bool trace)
    {
        (trace ? _traceView : _map).BringToFront();
        _dgvTrace.TabStop = trace;
        StyleToggle(_btnViewTrace, trace);
        StyleToggle(_btnViewMap, !trace);
    }

    /// <summary>Fila compacta: Origen [combo] ⇄ Destino [combo] [Calcular ruta].</summary>
    private Control BuildRouteSelector()
    {
        Card card = new() { Dock = DockStyle.Fill, Padding = new Padding(18, 6, 18, 6), Margin = new Padding(0, 0, 0, 12) };

        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.OriginLabelWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.SwapSlotWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.DestinationLabelWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.CalculateSlotWidth));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        Label Caption(string text) => new()
        {
            Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Ink, Font = Theme.SmallBold
        };

        _cmbOrigin      = NewCombo();
        _cmbDestination = NewCombo();
        _cmbOrigin.Anchor = _cmbDestination.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbOrigin.Margin = _cmbDestination.Margin = Padding.Empty;
        _cmbOrigin.AccessibleName = "Origen";
        _cmbDestination.AccessibleName = "Destino";

        t.Controls.Add(Caption("Origen"), 0, 0);
        t.Controls.Add(_cmbOrigin, 1, 0);

        _btnSwap = NewButton("", ButtonKind.Outline, UiMetrics.SwapButtonWidth, UiMetrics.SwapButtonHeight);
        _btnSwap.Font = Theme.Icons;
        _btnSwap.Margin = Padding.Empty;
        _btnSwap.Anchor = AnchorStyles.None;
        _btnSwap.AccessibleName = "Intercambiar origen y destino";
        _tips.SetToolTip(_btnSwap, "Intercambiar origen y destino");
        _btnSwap.Click += (_, _) =>
        {
            (_cmbOrigin.SelectedIndex, _cmbDestination.SelectedIndex) = (_cmbDestination.SelectedIndex, _cmbOrigin.SelectedIndex);
        };
        t.Controls.Add(_btnSwap, 2, 0);

        t.Controls.Add(Caption("Destino"), 3, 0);
        t.Controls.Add(_cmbDestination, 4, 0);

        _btnCalculate = NewButton("Calcular ruta", ButtonKind.Primary, UiMetrics.CalculateButtonWidth, UiMetrics.CalculateButtonHeight);
        _btnCalculate.Margin = Padding.Empty;
        _btnCalculate.Anchor = AnchorStyles.Right;
        _btnCalculate.Click += BtnCalculateRoute_Click;
        _tips.SetToolTip(_btnCalculate, "Usa el algoritmo de Dijkstra sobre la red de ejemplo.");
        t.Controls.Add(_btnCalculate, 5, 0);

        EventHandler clear = (_, _) => { if (!_loadingCombos) ShowRouteEmpty(); };
        _cmbOrigin.SelectedIndexChanged      += clear;
        _cmbDestination.SelectedIndexChanged += clear;

        card.Controls.Add(t);
        return card;
    }

    /// <summary>Hoja de ruta: distancia total arriba y, debajo, cada parada con el km del tramo y el acumulado.</summary>
    private Control BuildRouteDetail()
    {
        Card card = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 12) };

        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.DetailTitleHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.DetailSummaryHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.Controls.Add(NewCardTitle("Ruta calculada"), 0, 0);

        FlowLayoutPanel total = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
        _lblRouteCaption = new Label { Text = "Distancia total", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true, Margin = new Padding(0, 4, 0, 0), Visible = false };
        _lblRouteTotal   = new Label { Font = Theme.Figure, ForeColor = Theme.Ink, AutoSize = true, Margin = Padding.Empty, Visible = false };
        total.Controls.Add(_lblRouteCaption);
        total.Controls.Add(_lblRouteTotal);
        t.Controls.Add(total, 0, 1);

        Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
        _steps = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Margin = Padding.Empty
        };
        _steps.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.StepNumberWidth));
        _steps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _lblRouteHint = new Label
        {
            Dock = DockStyle.Top, ForeColor = Theme.Muted, Font = Theme.Body, AutoSize = false, Height = UiMetrics.RouteHintHeight
        };
        scroll.Controls.Add(_steps);
        scroll.Controls.Add(_lblRouteHint);
        t.Controls.Add(scroll, 0, 2);

        card.Controls.Add(t);
        ShowRouteEmpty();
        return card;
    }

    /// <summary>
    /// Cerrar y reabrir tramos: un combo con todos los tramos abiertos y una lista de tramos cerrados,
    /// cada uno con su botón Reabrir (la distancia original la guarda el servicio al cerrarlo).
    /// </summary>
    private Control BuildRoadCard()
    {
        Card card = new() { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8), Margin = Padding.Empty };

        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RoadPickerHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RoadPickerHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RoadPickerHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        TableLayoutPanel pick = new() { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty };
        pick.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.RoadLabelWidth));
        pick.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        pick.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.RoadButtonSlotWidth));
        pick.Controls.Add(new Label
        {
            Text = "Tramo", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Ink, Font = Theme.SmallBold
        }, 0, 0);

        _cmbRoad = NewCombo();
        _cmbRoad.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbRoad.Margin = new Padding(0, 6, 10, 0);
        _cmbRoad.AccessibleName = "Tramo que se cerrará";
        pick.Controls.Add(_cmbRoad, 1, 0);

        _btnCloseRoad = NewButton("Cerrar tramo", ButtonKind.Outline, UiMetrics.CloseRoadButtonWidth, UiMetrics.CloseRoadButtonHeight);
        _btnCloseRoad.Margin = new Padding(0, 4, 0, 0);
        _btnCloseRoad.Click += BtnCloseRoad_Click;
        pick.Controls.Add(_btnCloseRoad, 2, 0);

        pick.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.RemoveRoadButtonWidth + 8));
        _btnRemoveRoad = NewButton("Eliminar", ButtonKind.Outline, UiMetrics.RemoveRoadButtonWidth, UiMetrics.CloseRoadButtonHeight);
        _btnRemoveRoad.Margin = new Padding(8, 4, 0, 0);
        _btnRemoveRoad.Click += BtnRemoveRoad_Click;
        pick.Controls.Add(_btnRemoveRoad, 3, 0);
        t.Controls.Add(pick, 0, 0);

        _closedList = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true,
            AutoScroll = true, Margin = Padding.Empty
        };
        t.Controls.Add(BuildNewRoadRow(), 0, 1);
        t.Controls.Add(BuildNewVertexRow(), 0, 2);
        t.Controls.Add(_closedList, 0, 3);
        card.Controls.Add(t);
        HookDisabledTips(pick);
        return card;
    }

    /// <summary>Fila de alta de aristas: dos nodos, peso en km y sentido.</summary>
    private Control BuildNewRoadRow()
    {
        FlowLayoutPanel row = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty
        };
        row.Controls.Add(new Label
        {
            Text = "Nueva", AutoSize = false, Size = new Size(UiMetrics.RoadLabelWidth, UiMetrics.CloseRoadButtonHeight),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink, Font = Theme.SmallBold, Margin = new Padding(0, 4, 0, 0)
        });
        ComboBox NodeCombo(string name)
        {
            ComboBox combo = NewCombo();
            combo.Width = UiMetrics.NodeComboWidth;
            combo.Margin = new Padding(0, 6, 6, 0);
            combo.AccessibleName = name;
            for (int i = 0; i < _service.LogisticsGraph.VertexCount; i++) combo.Items.Add(NodeName(i));
            return combo;
        }
        _cmbEdgeFrom = NodeCombo("Nodo de origen de la arista");
        _cmbEdgeTo = NodeCombo("Nodo de destino de la arista");
        _cmbEdgeFrom.SelectedIndex = 0;
        _cmbEdgeTo.SelectedIndex = 1;
        _txtEdgeWeight = NewTextBox();
        _txtEdgeWeight.Width = UiMetrics.WeightBoxWidth;
        _txtEdgeWeight.Margin = new Padding(0, 6, 6, 0);
        _txtEdgeWeight.PlaceholderText = "km";
        _txtEdgeWeight.AccessibleName = "Peso en kilómetros";
        _chkTwoWay = new CheckBox
        {
            Text = "Doble sentido", Checked = true, AutoSize = true, Font = Theme.Small, ForeColor = Theme.Ink,
            Margin = new Padding(0, 8, 8, 0)
        };
        Button add = NewButton("Agregar arista", ButtonKind.Outline, UiMetrics.AddRoadButtonWidth, UiMetrics.CloseRoadButtonHeight);
        add.Margin = new Padding(0, 4, 0, 0);
        add.Click += BtnAddRoad_Click;
        _tips.SetToolTip(add, "Con un solo sentido, se circula del primer nodo al segundo.");
        foreach (Control c in new Control[] { _cmbEdgeFrom, _cmbEdgeTo, _txtEdgeWeight, _chkTwoWay, add })
            row.Controls.Add(c);
        return row;
    }

    /// <summary>Fila de alta de puntos: nombre, tipo y posición (en % del mapa, a mano o con un clic).</summary>
    private Control BuildNewVertexRow()
    {
        FlowLayoutPanel row = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty
        };
        row.Controls.Add(new Label
        {
            Text = "Punto", AutoSize = false, Size = new Size(UiMetrics.RoadLabelWidth, UiMetrics.CloseRoadButtonHeight),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink, Font = Theme.SmallBold, Margin = new Padding(0, 4, 0, 0)
        });

        _txtVertexName = NewTextBox();
        _txtVertexName.Width = UiMetrics.VertexNameWidth;
        _txtVertexName.Margin = new Padding(0, 6, 6, 0);
        _txtVertexName.PlaceholderText = "Nombre";
        _txtVertexName.MaxLength = _service.MaxVertexNameLength;
        _txtVertexName.AccessibleName = "Nombre del punto nuevo";
        _txtVertexName.TextChanged += (_, _) => UpdateVertexPreview();

        _cmbVertexType = NewCombo();
        _cmbVertexType.Width = UiMetrics.VertexTypeComboWidth;
        _cmbVertexType.Margin = new Padding(0, 6, 6, 0);
        _cmbVertexType.AccessibleName = "Tipo del punto nuevo";
        _cmbVertexType.Items.Add("Entrega");
        _cmbVertexType.Items.Add("Centro");
        _cmbVertexType.SelectedIndex = 0;
        _cmbVertexType.SelectedIndexChanged += (_, _) => UpdateVertexPreview();
        _tips.SetToolTip(_cmbVertexType,
            "Entrega: punto de entrega (solo destino). Centro: centro de distribución (también origen de pedidos y base de vehículos).");

        TextBox Percent(string placeholder, string name, string tip)
        {
            TextBox box = NewTextBox();
            box.Width = UiMetrics.PercentBoxWidth;
            box.Margin = new Padding(0, 6, 6, 0);
            box.PlaceholderText = placeholder;
            box.AccessibleName = name;
            box.TextChanged += (_, _) => UpdateVertexPreview();
            _tips.SetToolTip(box, tip);
            return box;
        }
        _txtVertexX = Percent("X %", "Posición horizontal en el mapa, de 0 a 100",
                              "Posición horizontal: 0 es el borde izquierdo del mapa y 100 el derecho.");
        _txtVertexY = Percent("Y %", "Posición vertical en el mapa, de 0 a 100",
                              "Posición vertical: 0 es el borde superior del mapa y 100 el inferior.");

        _btnPickOnMap = NewButton("En el mapa", ButtonKind.Outline, UiMetrics.PickOnMapButtonWidth, UiMetrics.CloseRoadButtonHeight);
        _btnPickOnMap.Margin = new Padding(0, 4, 6, 0);
        _btnPickOnMap.Click += (_, _) => SetPickOnMap(!_map.PickMode);
        _tips.SetToolTip(_btnPickOnMap, "Active el modo y haga clic en el mapa para fijar la posición del punto.");

        Button add = NewButton("Agregar punto", ButtonKind.Outline, UiMetrics.AddRoadButtonWidth, UiMetrics.CloseRoadButtonHeight);
        add.Margin = new Padding(0, 4, 0, 0);
        add.Click += BtnAddVertex_Click;
        _tips.SetToolTip(add, "El punto nace sin tramos: conéctelo con «Agregar arista» para que tenga camino.");

        foreach (Control c in new Control[] { _txtVertexName, _cmbVertexType, _txtVertexX, _txtVertexY, _btnPickOnMap, add })
            row.Controls.Add(c);
        return row;
    }

    private static string PercentOf(float normalized) =>
        Math.Round(normalized * UiMetrics.MapPercentScale).ToString(CultureInfo.InvariantCulture);

    /// <summary>Lee una posición escrita como porcentaje (0 a 100) y la devuelve de 0 a 1; <c>null</c> si no es válida.</summary>
    private static double? ParsePercent(string text) =>
        double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
        && value >= 0 && value <= UiMetrics.MapPercentScale
            ? value / UiMetrics.MapPercentScale : null;

    private LogisticsNodeType VertexType =>
        _cmbVertexType.SelectedIndex == 1 ? LogisticsNodeType.DistributionCenter : LogisticsNodeType.DeliveryPoint;

    private void SetPickOnMap(bool on)
    {
        _map.PickMode = on;
        StyleToggle(_btnPickOnMap, on);
        UpdateVertexPreview();
    }

    /// <summary>Dibuja en el mapa el contorno del punto que se va a agregar mientras se captura o se elige su lugar.</summary>
    private void UpdateVertexPreview()
    {
        if (_map is null || _txtVertexName is null) return;
        bool show = _map.PickMode || _txtVertexName.Text.Length > 0;
        double? x = ParsePercent(_txtVertexX.Text), y = ParsePercent(_txtVertexY.Text);
        _map.SetPreview(show && x is not null && y is not null ? new PointF((float)x, (float)y) : null, VertexType);
    }

    private void BtnAddVertex_Click(object? sender, EventArgs e)
    {
        if (ParsePercent(_txtVertexX.Text) is not { } x || ParsePercent(_txtVertexY.Text) is not { } y)
        {
            ShowStatus("Escriba la posición X e Y como números de 0 a 100, o use «En el mapa» y haga clic.", Tone.Warn);
            (ParsePercent(_txtVertexX.Text) is null ? _txtVertexX : _txtVertexY).Focus();
            return;
        }

        LogisticsNode node;
        try
        {
            node = _service.AddVertex(_txtVertexName.Text, VertexType, x, y);
        }
        catch (ArgumentException ex)
        {
            ShowStatus(ex.Message, Tone.Warn);
            _txtVertexName.Focus();
            return;
        }
        catch (InvalidOperationException ex)
        {
            ShowStatus(ex.Message, Tone.Warn);
            return;
        }

        _txtVertexName.Clear();
        _txtVertexX.Clear();
        _txtVertexY.Clear();
        SetPickOnMap(false);
        RefreshVertexControls();
        NetworkChanged($"Punto agregado: {node.Name} ({node.NodeId}). Aún no tiene tramos: conéctelo con «Agregar arista».");
    }

    /// <summary>
    /// Tras agregar o importar vértices: recarga los combos de Rutas, las columnas de la traza, los combos de
    /// origen y destino de Despacho y los de la flota, y redibuja el mapa.
    /// </summary>
    private void RefreshVertexControls()
    {
        LoadRoutingCombos();
        for (int i = _cmbEdgeFrom.Items.Count; i < _service.LogisticsGraph.VertexCount; i++)
        {
            _cmbEdgeFrom.Items.Add(NodeName(i));
            _cmbEdgeTo.Items.Add(NodeName(i));
        }
        SyncTraceColumns();
        RefreshDispatchVertexControls();
        RefreshFleetCenters();
        _map.Invalidate();
    }

    private void BtnAddRoad_Click(object? sender, EventArgs e)
    {
        if (!double.TryParse(_txtEdgeWeight.Text.Trim().Replace(',', '.'), NumberStyles.Float,
                             CultureInfo.InvariantCulture, out double weight))
        {
            ShowStatus("Escriba el peso en km como un número mayor que cero (ej. 7.5).", Tone.Warn);
            _txtEdgeWeight.Focus();
            return;
        }

        try
        {
            _service.AddRoad(_cmbEdgeFrom.SelectedIndex, _cmbEdgeTo.SelectedIndex, weight, _chkTwoWay.Checked);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            ShowStatus(ex.Message, Tone.Warn);
            return;
        }
        _txtEdgeWeight.Clear();
        NetworkChanged($"Arista agregada: {_cmbEdgeFrom.Text} {(_chkTwoWay.Checked ? "—" : "→")} {_cmbEdgeTo.Text} · {weight:0.#} km.");
    }

    private void BtnRemoveRoad_Click(object? sender, EventArgs e)
    {
        if (_cmbRoad.SelectedIndex < 0) return;
        RoadSegment road = _roadChoices[_cmbRoad.SelectedIndex];
        string name = DescribeRoad(road);
        try
        {
            _service.RemoveRoad(road.From, road.To);
        }
        catch (InvalidOperationException ex)
        {
            ShowStatus(ex.Message, Tone.Warn);
            return;
        }
        NetworkChanged($"Arista eliminada: {name}.");
    }

    /// <summary>Tras cambiar la red: tramos, ruta mostrada, alcanzabilidad y tablas de Despacho.</summary>
    private void NetworkChanged(string message)
    {
        RefreshRoadControls();
        RecalculateShownRoute();
        RefreshDeliveryPointItems();
        RefreshOrdersGrid();
        UpdateQueueStatus();
        ShowStatus(message, Tone.Success);
    }

    /// <summary>Recarga el combo de tramos abiertos, la lista de tramos cerrados y los tramos punteados del mapa.</summary>
    private void RefreshRoadControls()
    {
        _roadChoices = _service.GetOpenRoads();
        _cmbRoad.Items.Clear();
        foreach (RoadSegment road in _roadChoices)
            _cmbRoad.Items.Add(DescribeRoad(road));
        if (_cmbRoad.Items.Count > 0) _cmbRoad.SelectedIndex = 0;
        SetAvailability(_btnCloseRoad, _roadChoices.Length > 0,
            "Elimina el tramo elegido (en ambos sentidos si es de doble sentido) y recalcula la ruta.",
            "No quedan tramos abiertos para cerrar.");
        SetAvailability(_btnRemoveRoad, _roadChoices.Length > 0,
            "Borra definitivamente la arista elegida (no se puede deshacer).",
            "No quedan tramos abiertos para eliminar. Reabra uno primero.");

        RoadSegment[] closed = _service.GetClosedRoads();
        _closedList.SuspendLayout();
        _closedList.Controls.Clear();
        _closedList.Controls.Add(new Label
        {
            Text = closed.Length == 0 ? "Tramos cerrados: ninguno." : "Tramos cerrados:",
            AutoSize = false, Size = new Size(closed.Length == 0 ? UiMetrics.NoClosedRoadsWidth : UiMetrics.ClosedRoadLabelWidth, UiMetrics.ClosedRoadLabelHeight),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink,
            Font = Theme.SmallBold, Margin = new Padding(0, 0, 8, 0)
        });
        foreach (RoadSegment road in closed)
        {
            RoadSegment captured = road;
            FlowLayoutPanel item = new()
            {
                AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
                Margin = new Padding(0, 0, 14, 2)
            };
            item.Controls.Add(new Label
            {
                Text = DescribeRoad(road), AutoSize = true, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Theme.Danger, Font = Theme.Body, Margin = new Padding(0, 5, 6, 0)
            });
            Button reopen = NewButton("Reabrir", ButtonKind.Outline, UiMetrics.ReopenButtonWidth, UiMetrics.ReopenButtonHeight);
            reopen.Margin = Padding.Empty;
            reopen.AccessibleName = $"Reabrir {DescribeRoad(road)}";
            reopen.Click += (_, _) => ReopenRoad(captured);
            item.Controls.Add(reopen);
            _closedList.Controls.Add(item);
        }
        _closedList.ResumeLayout();
        _map?.SetClosedRoads(closed);
        UpdateClosedRouteNote();
    }

    /// <summary>
    /// Si la ruta activa que se muestra pasa por un tramo cerrado después de la salida, lo dice bajo el mapa
    /// (el servicio decide qué tramos usa; el mapa dibuja ese segmento punteado en rojo).
    /// </summary>
    private void UpdateClosedRouteNote()
    {
        if (_lblClosedRouteNote is null) return;

        Vehicle? vehicle = _shownActiveVehicle is null ? null : _service.Fleet.FindById(_shownActiveVehicle);
        RoadSegment[] used = vehicle?.ActiveRoute is { } route ? _service.GetClosedRoadsOnRoute(route) : Array.Empty<RoadSegment>();
        if (vehicle is null || used.Length == 0)
        {
            _lblClosedRouteNote.Visible = false;
            return;
        }

        string names = "";
        for (int i = 0; i < used.Length; i++)
            names += (i == 0 ? "" : " y ") + RoadName(used[i]);
        _lblClosedRouteNote.Text = $"{vehicle.VehicleId} salió antes del cierre de {names}; su hoja de ruta no cambia en camino";
        _lblClosedRouteNote.Visible = true;
    }

    /// <summary>Nombre del tramo sin la distancia: «Centro Norte — Almacén Este» (con flecha si es de un sentido).</summary>
    private string RoadName(RoadSegment road)
    {
        string from = _service.LogisticsGraph.GetNode(road.From).Name;
        string to   = _service.LogisticsGraph.GetNode(road.To).Name;
        return road.IsBidirectional ? $"{from} — {to}" : $"{from} → {to}";
    }

    private string DescribeRoad(RoadSegment road)
    {
        string from = _service.LogisticsGraph.GetNode(road.From).Name;
        string to   = _service.LogisticsGraph.GetNode(road.To).Name;
        return road.IsBidirectional
            ? $"{from} — {to} · {road.Weight:0.#} km"
            : $"{from} → {to} · {road.Weight:0.#} km (un sentido)";
    }

    private void BtnCloseRoad_Click(object? sender, EventArgs e)
    {
        if (_cmbRoad.SelectedIndex < 0) return;
        RoadSegment road = _roadChoices[_cmbRoad.SelectedIndex];

        if (!_service.CloseRoad(road.From, road.To))
        {
            ShowStatus("Ese tramo ya no existe.", Tone.Warn);
            RefreshRoadControls();
            return;
        }

        NetworkChanged($"Tramo cerrado: {DescribeRoad(road)}.");
    }

    private void ReopenRoad(RoadSegment road)
    {
        try
        {
            _service.ReopenRoad(road.From, road.To);
        }
        catch (InvalidOperationException ex)
        {
            ShowStatus(ex.Message, Tone.Warn);
            RefreshRoadControls();
            return;
        }

        NetworkChanged($"Tramo reabierto: {DescribeRoad(road)}.");
    }

    /// <summary>Si hay una ruta calculada en pantalla, la recalcula con la red actualizada.</summary>
    private void RecalculateShownRoute()
    {
        if (_shownSource >= 0) ShowCalculatedRoute(_shownSource, _shownDestination);
    }

    private int OriginNode      => _cmbOrigin.SelectedIndex < 0 ? -1 : _nodeOrder[_cmbOrigin.SelectedIndex];
    private int DestinationNode => _cmbDestination.SelectedIndex < 0 ? -1 : _nodeOrder[_cmbDestination.SelectedIndex];

    private void BtnCalculateRoute_Click(object? sender, EventArgs e)
    {
        int source = OriginNode, dest = DestinationNode;
        if (source < 0 || dest < 0)
        {
            ShowStatus("Elija un origen y un destino.", Tone.Warn);
            return;
        }
        ShowCalculatedRoute(source, dest);
    }

    private void ShowCalculatedRoute(int source, int dest)
    {
        _shownActiveVehicle = null;   // se muestra una ruta calculada, no la de un vehículo
        UpdateClosedRouteNote();
        var (distance, _) = _service.CalculateOptimalRoute(source, dest);
        int[] path = _service.GetOptimalRoutePath(source, dest);

        if (distance == double.MaxValue || path.Length == 0)
        {
            string reason = _service.ExplainNoRoute(source, dest);
            ShowRouteEmpty("Sin camino: el destino no está conectado a la red.\r\n\r\n" + reason);
            _shownSource = source;
            _shownDestination = dest;   // se recalcula si se reabre un tramo
            ShowStatus("Sin camino entre los puntos elegidos.", Tone.Warn);
            return;
        }

        _map.ShowRoute(path, source, dest);
        ShowRouteSteps(path, distance);
        FillTrace(source);
        _shownSource = source;
        _shownDestination = dest;
        _map.AccessibleDescription = $"Ruta de {_cmbOrigin.Text} a {_cmbDestination.Text}: {distance:0.#} km.";
        ShowStatus(source == dest
            ? "El origen y el destino son el mismo punto."
            : $"Ruta calculada: {distance:0.#} km en {path.Length - 1} tramo(s).", Tone.Success);
    }

    /// <summary>
    /// Reconstruye el combo de rutas activas: «Ninguno» y solo los vehículos que tienen una ruta activa.
    /// Sin ninguna, el combo se deshabilita y su ToolTip explica por qué.
    /// </summary>
    private void RefreshActiveRouteCombo()
    {
        if (_cmbActiveRoute is null) return;
        string? previous = _cmbActiveRoute.SelectedIndex > 0 && _cmbActiveRoute.SelectedIndex <= _activeRouteVehicles.Length
            ? _activeRouteVehicles[_cmbActiveRoute.SelectedIndex - 1] : null;

        int count = 0;
        for (int i = 0; i < _service.Fleet.Count; i++)
            if (_service.Fleet[i].ActiveRoute is not null) count++;
        string[] ids = new string[count];
        int k = 0;
        for (int i = 0; i < _service.Fleet.Count; i++)
            if (_service.Fleet[i].ActiveRoute is not null) ids[k++] = _service.Fleet[i].VehicleId;

        _cmbActiveRoute.SelectedIndexChanged -= CmbActiveRoute_Changed;
        _cmbActiveRoute.Items.Clear();
        _cmbActiveRoute.Items.Add("Ninguno");
        foreach (string id in ids) _cmbActiveRoute.Items.Add($"Ruta de {id}");
        _activeRouteVehicles = ids;
        int index = previous is null ? 0 : Array.IndexOf(ids, previous) + 1;
        _cmbActiveRoute.SelectedIndex = index;
        _cmbActiveRoute.SelectedIndexChanged += CmbActiveRoute_Changed;

        SetAvailability(_cmbActiveRoute, count > 0,
            "Dibuja en el mapa la hoja de ruta con la que salió el vehículo.",
            "Ningún vehículo tiene una ruta activa. Dé salida a uno desde Despacho.");

        if (previous is not null && index == 0) ShowRouteEmpty();   // su ruta ya no existe (p. ej. se deshizo la salida)
    }

    /// <summary>Muestra en el mapa y en el detalle la ruta activa del vehículo elegido.</summary>
    private void CmbActiveRoute_Changed(object? sender, EventArgs e)
    {
        if (_cmbActiveRoute.SelectedIndex <= 0)
        {
            ShowRouteEmpty();
            return;
        }

        Vehicle? vehicle = _service.Fleet.FindById(_activeRouteVehicles[_cmbActiveRoute.SelectedIndex - 1]);
        if (vehicle?.ActiveRoute is not { } route)
        {
            ShowRouteEmpty($"{vehicle?.VehicleId ?? "El vehículo"} ya no tiene una ruta activa.");
            return;
        }

        SetRouteView(trace: false);
        _shownSource = -1;   // no es una ruta calculada: no se recalcula al cerrar tramos
        _shownActiveVehicle = vehicle.VehicleId;
        _map.ShowRoute(route.Nodes, route.Nodes[0], route.Nodes[^1]);
        ShowRouteSteps(route.Nodes, route.TotalDistanceKm);
        UpdateClosedRouteNote();
        ShowStatus($"Ruta activa de {vehicle.VehicleId}: {route.TotalDistanceKm:0.#} km, {route.Stops.Length} parada(s).",
                   Tone.Success);
    }

    private void ShowRouteEmpty(string? message = null)
    {
        if (_map is null) return;
        if (_cmbActiveRoute.SelectedIndex != 0) _cmbActiveRoute.SelectedIndex = 0;
        _shownSource = _shownDestination = -1;
        _shownActiveVehicle = null;
        UpdateClosedRouteNote();
        _map.ClearRoute();
        ClearTrace();
        _steps.Controls.Clear();
        _steps.RowStyles.Clear();
        _steps.RowCount = 0;
        _lblRouteTotal.Visible = _lblRouteCaption.Visible = false;
        _lblRouteHint.Text = message ?? "Elija un origen y un destino y presione Calcular ruta.";
        _lblRouteHint.Visible = true;
    }

    /// <summary>Hoja de ruta: una fila por parada con el nombre, el tramo recorrido y el acumulado.</summary>
    private void ShowRouteSteps(int[] path, double distance)
    {
        _lblRouteHint.Visible  = false;
        _lblRouteCaption.Visible = _lblRouteTotal.Visible = true;
        _lblRouteTotal.Text = $"{distance:0.#} km";

        _steps.SuspendLayout();
        _steps.Controls.Clear();
        _steps.RowStyles.Clear();
        _steps.RowCount = 0;

        double accumulated = 0;
        for (int k = 0; k < path.Length; k++)
        {
            LogisticsNode node = _service.LogisticsGraph.GetNode(path[k]);
            double leg = k == 0 ? 0 : EdgeWeight(path[k - 1], path[k]);
            accumulated += leg;
            string detail = k == 0
                ? $"{Theme.NodeTypeText(node.NodeType)} · salida"
                : $"{Theme.NodeTypeText(node.NodeType)} · +{leg:0.#} km · acum. {accumulated:0.#} km";

            AddStepRow(new Label
            {
                Text = (k + 1).ToString(), Font = Theme.Semibold, ForeColor = Theme.Primary,
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft, Margin = new Padding(0, 2, 0, 0)
            }, StopLabel(node.Name, detail), 46);
        }
        _steps.ResumeLayout();
    }

    private static Control StopLabel(string name, string detail)
    {
        Panel p = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        p.Controls.Add(new Label { Text = detail, Dock = DockStyle.Top, Height = UiMetrics.StepDetailHeight, Font = Theme.Small, ForeColor = Theme.Muted });
        p.Controls.Add(new Label { Text = name, Dock = DockStyle.Top, Height = UiMetrics.StepNameHeight, Font = Theme.Semibold, ForeColor = Theme.Ink });
        return p;
    }

    private void AddStepRow(Control marker, Control content, int height)
    {
        int row = _steps.RowCount++;
        _steps.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        _steps.Controls.Add(marker, 0, row);
        _steps.Controls.Add(content, 1, row);
    }

    private double EdgeWeight(int from, int to)
    {
        for (RoadEdge? edge = _service.LogisticsGraph.GetAdjacencyHead(from); edge is not null; edge = edge.Next)
            if (edge.Destination == to) return edge.Weight;
        return 0;
    }

    /// <summary>
    /// Carga los combos de origen y destino con los nodos del grafo, agrupados por tipo
    /// (centros de distribución, almacenes y puntos de entrega), con el formato «Centro Norte (0)».
    /// </summary>
    private void LoadRoutingCombos()
    {
        int n = _service.LogisticsGraph.VertexCount;
        int previousOrigin = OriginNode, previousDestination = DestinationNode;
        _loadingCombos = true;
        _cmbOrigin.Items.Clear();
        _cmbDestination.Items.Clear();
        _nodeOrder = new int[n];
        int k = 0, firstDelivery = 0;
        foreach (LogisticsNodeType type in new[] { LogisticsNodeType.DistributionCenter, LogisticsNodeType.Warehouse, LogisticsNodeType.DeliveryPoint })
        {
            if (type == LogisticsNodeType.DeliveryPoint) firstDelivery = k;
            for (int i = 0; i < n; i++)
            {
                LogisticsNode node = _service.LogisticsGraph.GetNode(i);
                if (node.NodeType != type) continue;
                _nodeOrder[k++] = i;
                _cmbOrigin.Items.Add($"{node.Name} ({i})");
                _cmbDestination.Items.Add($"{node.Name} ({i})");
            }
        }
        int originIndex = Array.IndexOf(_nodeOrder, previousOrigin);
        int destinationIndex = Array.IndexOf(_nodeOrder, previousDestination);
        _cmbOrigin.SelectedIndex      = originIndex < 0 ? 0 : originIndex;
        _cmbDestination.SelectedIndex = destinationIndex < 0 ? firstDelivery : destinationIndex;
        _loadingCombos = false;
        RefreshRoadControls();
    }
}
