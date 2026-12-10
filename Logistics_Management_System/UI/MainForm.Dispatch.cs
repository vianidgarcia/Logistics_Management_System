using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.UI.Controls;

namespace Logistics_Management_System.UI;

// Página 1: registrar envíos, asignar por prioridad, dar salida a los vehículos, entregar, cancelar y deshacer.
// Este archivo arma la página (campos y construcción); el resto está en MainForm.Dispatch.Actions/Grid/Messages.cs.
public sealed partial class MainForm
{

    private TextBox  _txtCustomerName = null!;

    private TextBox  _txtAddress      = null!;

    private ComboBox _cmbDeliveryPoint = null!;

    private ComboBox _cmbOrderOrigin = null!;

    private ComboBox _cmbTripOrigin = null!;

    private LogisticsNode[] _deliveryPoints = Array.Empty<LogisticsNode>();

    private TextBox  _txtTracking     = null!;

    private TextBox  _txtDescription  = null!;

    private TextBox  _txtWeight       = null!;

    private ComboBox _cmbPriority     = null!;

    private Button   _btnRegister     = null!;

    private Button   _btnClear        = null!;

    private Button   _btnHideForm     = null!;

    private Button   _btnNewShipment  = null!;

    private Button   _btnAssign       = null!;

    private Button   _btnUndo         = null!;

    private ComboBox _cmbVehicle      = null!;

    private bool     _refreshingVehicleCombo;

    private Label    _lblVehicleLoad  = null!;

    private Button   _btnDepart       = null!;

    private Button   _btnCancelOrder  = null!;

    private Button   _btnDeliver      = null!;

    private TextBox  _txtSearch       = null!;

    private Button   _btnSearch       = null!;

    private Label    _lblNext         = null!;

    private Control  _resultStrip     = null!;

    private Label    _resultIcon      = null!;

    private Label    _resultText      = null!;

    private int[]    _highlightIds    = Array.Empty<int>();

    private readonly System.Windows.Forms.Timer _highlightTimer = new() { Interval = UiMetrics.RowHighlightMs };

    private Label    _lblOrdersEmpty  = null!;

    private DataGridView _dgvOrders   = null!;

    private Label    _lblShowing        = null!;

    private TableLayoutPanel _dispatchBody = null!;

    private Control  _registerCard    = null!;

    private readonly Button[] _flowButtons = new Button[6];

    private readonly Button[] _priorityChips = new Button[2];

    private OrderStatus? _statusFilter;

    private ShipmentPriority? _priorityFilter;

    private Button _btnFile = null!;

    private ContextMenuStrip _menuFile = null!;

    private ContextMenuStrip _menuOrder = null!;

    private ToolStripMenuItem _miDeliver = null!;

    private ToolStripMenuItem _miCancel = null!;

    private OrderSortCriteria _sortCriteria = OrderSortCriteria.DispatchTurn;   // primero los pendientes, por turno

    private bool _sortDescending;

    /// <summary>Estados de la franja de flujo, en el orden en que se muestran.</summary>
    private static readonly OrderStatus[] FlowStatuses =
    {
        OrderStatus.Pending, OrderStatus.Assigned, OrderStatus.InTransit, OrderStatus.Delivered, OrderStatus.Cancelled
    };

    /// <summary>Alto del formulario de registro desplegado (dos filas compactas).</summary>
    

    private Control BuildDispatchPage()
    {
        Panel page = new();
        _btnNewShipment = NewButton("+ Nuevo envío", ButtonKind.Outline, UiMetrics.NewShipmentButtonWidth, UiMetrics.NewShipmentButtonHeight);
        _btnNewShipment.Margin = Padding.Empty;
        _btnNewShipment.Click += (_, _) => SetRegisterFormVisible(_dispatchBody.RowStyles[1].Height == 0);
        _tips.SetToolTip(_btnNewShipment, "Mostrar u ocultar el formulario para registrar un envío.");

        _dispatchBody = NewPageBody(new RowStyle(SizeType.Absolute, 0), new RowStyle(SizeType.Percent, 100),
                                    new RowStyle(SizeType.Absolute, UiMetrics.FleetCardHeight));
        _dispatchBody.Controls.Add(NewPageHeader("Despacho",
            "Registre envíos y asigne primero los de mayor prioridad a un vehículo.", BuildHeaderActions()), 0, 0);
        _registerCard = BuildRegisterCard();
        _registerCard.Visible = false;
        _dispatchBody.Controls.Add(_registerCard, 0, 1);
        _dispatchBody.Controls.Add(BuildCatalogCard(), 0, 2);
        _dispatchBody.Controls.Add(BuildDispatchFleetCard(), 0, 3);
        page.Controls.Add(_dispatchBody);
        return page;
    }

    /// <summary>
    /// Acciones del encabezado, a la derecha del título: caja «Buscar guía…» con su botón, el menú «Archivo ▾»
    /// (Importar…, Exportar…) y «+ Nuevo envío».
    /// </summary>
    private Control BuildHeaderActions()
    {
        FlowLayoutPanel bar = new()
        {
            AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = Padding.Empty
        };

        _txtSearch = NewTextBox();
        _txtSearch.PlaceholderText = "Buscar guía…";
        _txtSearch.CharacterCasing = CharacterCasing.Upper;
        _txtSearch.Width = UiMetrics.SearchBoxWidth;
        _txtSearch.Margin = new Padding(0, 6, 6, 0);
        _txtSearch.AccessibleName = "Buscar guía";
        _txtSearch.Enter += (_, _) => AcceptButton = _btnSearch;
        _txtSearch.Leave += (_, _) => AcceptButton = _btnRegister;
        _tips.SetToolTip(_txtSearch, "La búsqueda usa el árbol AVL: O(log n).");
        bar.Controls.Add(_txtSearch);

        _btnSearch = NewButton("Buscar", ButtonKind.Outline, UiMetrics.SearchButtonWidth, UiMetrics.SearchButtonHeight);
        _btnSearch.Margin = new Padding(0, 0, 12, 0);
        _btnSearch.Click += BtnSearch_Click;
        bar.Controls.Add(_btnSearch);

        _menuFile = new ContextMenuStrip();
        ToolStripMenuItem import = new("Importar…") { ToolTipText = "Cargar pedidos desde un archivo JSON (hay un ejemplo de 50 en la carpeta Data)." };
        ToolStripMenuItem export = new("Exportar…") { ToolTipText = "Guardar los pedidos registrados en un archivo JSON." };
        import.Click += BtnImport_Click;
        export.Click += BtnExport_Click;
        _menuFile.Items.Add(import);
        _menuFile.Items.Add(export);
        _menuFile.ShowItemToolTips = true;

        _btnFile = NewButton("Archivo ▾", ButtonKind.Outline, UiMetrics.FileButtonWidth, UiMetrics.FileButtonHeight);
        _btnFile.Margin = new Padding(0, 0, 12, 0);
        _btnFile.AccessibleName = "Archivo: importar o exportar pedidos";
        _btnFile.Click += (_, _) => _menuFile.Show(_btnFile, new Point(0, _btnFile.Height));
        bar.Controls.Add(_btnFile);

        bar.Controls.Add(_btnNewShipment);
        return bar;
    }

    /// <summary>Despliega o pliega el formulario de registro; al plegarlo la tabla recupera el espacio.</summary>
    private void SetRegisterFormVisible(bool visible)
    {
        _registerCard.Visible = visible;
        _dispatchBody.RowStyles[1] = new RowStyle(SizeType.Absolute, visible ? UiMetrics.RegisterCardHeight : 0);
        // Con el formulario abierto, la flota se reduce a su conteo por centro para no ahogar la tabla
        _dispatchBody.RowStyles[3] = new RowStyle(SizeType.Absolute,
            visible ? UiMetrics.FleetCollapsedHeight : UiMetrics.FleetCardHeight);
        _dgvFleet.Visible = _fleetActions.Visible = !visible;
        _btnNewShipment.Text = visible ? "Ocultar formulario" : "+ Nuevo envío";
        _btnNewShipment.Width = visible ? UiMetrics.HideShipmentButtonWidth : UiMetrics.NewShipmentButtonWidth;
        if (visible)
        {
            RefreshDeliveryPointItems();   // los tramos pudieron cerrarse o reabrirse en Rutas
            _txtCustomerName.Focus();
        }
    }

    private Control BuildRegisterCard()
    {
        Card card = new() { Dock = DockStyle.Fill };

        // Dos filas compactas de 5 columnas (los mismos anchos en ambas para que queden alineadas).
        TableLayoutPanel grid = new() { Dock = DockStyle.Fill, ColumnCount = 5, RowCount = 2, Margin = Padding.Empty };
        for (int i = 0; i < grid.ColumnCount; i++)
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        _txtCustomerName = NewTextBox();
        _txtAddress      = NewTextBox();
        _deliveryPoints  = _service.GetDeliveryPoints();
        _cmbDeliveryPoint = NewCombo();
        foreach (LogisticsNode point in _deliveryPoints)
            _cmbDeliveryPoint.Items.Add(string.Empty);
        RefreshDeliveryPointItems();
        _cmbDeliveryPoint.SelectedIndex = 0;
        _cmbOrderOrigin = NewCombo();
        foreach (int center in _service.GetDistributionCenters()) _cmbOrderOrigin.Items.Add(NodeName(center));
        _cmbOrderOrigin.SelectedIndex = 0;
        _cmbOrderOrigin.SelectedIndexChanged += (_, _) => RefreshDeliveryPointItems();
        _txtTracking     = NewTextBox();
        _txtTracking.CharacterCasing = CharacterCasing.Upper;
        _txtTracking.Font = Theme.Mono;
        _txtDescription  = NewTextBox();
        _txtWeight       = NewTextBox();
        _txtWeight.PlaceholderText = "ej. 3.5";
        _cmbPriority = NewCombo();
        _cmbPriority.Items.AddRange(new object[] { "Express", "Estándar" });
        _cmbPriority.SelectedIndex = 1;

        grid.Controls.Add(ValidatedField("Cliente", _txtCustomerName), 0, 0);
        grid.Controls.Add(ValidatedField("N° de guía", _txtTracking), 1, 0);
        grid.Controls.Add(Field("Origen (centro)", _cmbOrderOrigin), 2, 0);
        grid.Controls.Add(Field("Destino (punto de entrega)", _cmbDeliveryPoint), 3, 0);
        grid.Controls.Add(Field("Prioridad", _cmbPriority), 4, 0);

        grid.Controls.Add(Field("Dirección (opcional)", _txtAddress), 0, 1);
        grid.Controls.Add(Field("Descripción (opcional)", _txtDescription), 1, 1);
        grid.Controls.Add(ValidatedField("Peso (kg)", _txtWeight), 2, 1);

        _btnRegister = NewButton("Registrar envío", ButtonKind.Primary, UiMetrics.RegisterButtonWidth, UiMetrics.RegisterButtonHeight);
        _btnRegister.Margin = new Padding(0, 0, 8, 0);
        _btnRegister.Click += BtnRegister_Click;
        _btnClear = NewButton("Limpiar", ButtonKind.Outline, UiMetrics.FormButtonWidth, UiMetrics.FormButtonHeight);
        _btnClear.Margin = new Padding(0, 0, 8, 0);
        _btnClear.Click += (_, _) => ClearRegistrationForm();
        _btnHideForm = NewButton("Ocultar", ButtonKind.Outline, UiMetrics.FormButtonWidth, UiMetrics.FormButtonHeight);
        _btnHideForm.Margin = Padding.Empty;
        _btnHideForm.Click += (_, _) => SetRegisterFormVisible(false);

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Margin = Padding.Empty, Padding = new Padding(0, 22, 0, 0)
        };
        actions.Controls.Add(_btnRegister);
        actions.Controls.Add(_btnClear);
        actions.Controls.Add(_btnHideForm);
        grid.Controls.Add(actions, 3, 1);
        grid.SetColumnSpan(actions, 2);

        foreach (TextBox tb in new[] { _txtCustomerName, _txtTracking, _txtWeight })
            tb.TextChanged += (s, _) => SetFieldError((TextBox)s!, string.Empty);

        card.Controls.Add(grid);
        return card;
    }

    /// <summary>
    /// Campo de texto con validación en línea: un marco que se pone rojo y un texto pequeño debajo.
    /// El marco es el padre del cuadro de texto y guarda en <c>Tag</c> la etiqueta del mensaje.
    /// </summary>
    private static Panel ValidatedField(string caption, TextBox input)
    {
        if (!ReferenceEquals(input.Font, Theme.Mono)) input.Font = Theme.Body;
        Panel p = new() { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 16, 0), Margin = Padding.Empty };

        Label error = new()
        {
            Dock = DockStyle.Top, Height = UiMetrics.ErrorLabelHeight, Font = Theme.Small, ForeColor = Theme.Danger,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, AccessibleRole = AccessibleRole.Alert
        };
        Panel frame = new()
        {
            Dock = DockStyle.Top, Padding = new Padding(1), BackColor = Theme.Card, Tag = error,
            Height = input.PreferredHeight + UiMetrics.InputBorderExtra
        };
        input.Dock = DockStyle.Fill;
        frame.Controls.Add(input);

        // En Dock, el control agregado último queda arriba: mensaje abajo, marco en medio, etiqueta arriba.
        p.Controls.Add(error);
        p.Controls.Add(frame);
        p.Controls.Add(new Label
        {
            Text = caption, Dock = DockStyle.Top, Height = UiMetrics.FieldLabelHeight, ForeColor = Theme.Ink,
            Font = Theme.SmallBold, TextAlign = ContentAlignment.BottomLeft, UseMnemonic = true
        });
        return p;
    }

    /// <summary>Marca el campo en rojo con su mensaje; con texto vacío quita la marca.</summary>
    private static void SetFieldError(TextBox box, string message)
    {
        if (box.Parent is not Panel frame || frame.Tag is not Label error) return;
        frame.BackColor = message.Length > 0 ? Theme.Danger : Theme.Card;
        error.Text = message;
        box.AccessibleDescription = message;
    }

    private void ClearFieldErrors()
    {
        SetFieldError(_txtCustomerName, string.Empty);
        SetFieldError(_txtTracking, string.Empty);
        SetFieldError(_txtWeight, string.Empty);
    }

    /// <summary>
    /// Escribe en el combo de destino los puntos de entrega, marcando los que no tienen camino desde el depósito:
    /// «Punto H — CP 25799 (sin acceso)». Conserva la selección.
    /// </summary>
    private void RefreshDeliveryPointItems()
    {
        if (_cmbOrderOrigin is null) return;
        bool[] reachable = _service.GetReachability(
            _service.GetDistributionCenters()[Math.Max(0, _cmbOrderOrigin.SelectedIndex)]);
        int selected = _cmbDeliveryPoint.SelectedIndex;
        for (int i = 0; i < _deliveryPoints.Length; i++)
        {
            LogisticsNode point = _deliveryPoints[i];
            _cmbDeliveryPoint.Items[i] = $"{point.Name}{(point.PostalCode.Length > 0 ? $" — CP {point.PostalCode}" : string.Empty)}" +
                                         (reachable[point.NodeId] ? string.Empty : " (sin acceso)");
        }
        if (selected >= 0 && selected < _deliveryPoints.Length)
            _cmbDeliveryPoint.SelectedIndex = selected;
    }

    /// <summary>
    /// Agrega a los combos de destino y de origen (pedido y viaje) los puntos y centros nuevos del grafo.
    /// Los vértices solo se agregan al final, así que basta completar los que faltan sin tocar la selección.
    /// </summary>
    private void RefreshDispatchVertexControls()
    {
        _deliveryPoints = _service.GetDeliveryPoints();
        while (_cmbDeliveryPoint.Items.Count < _deliveryPoints.Length)
            _cmbDeliveryPoint.Items.Add(string.Empty);

        int[] centers = _service.GetDistributionCenters();
        for (int i = _cmbOrderOrigin.Items.Count; i < centers.Length; i++)
        {
            _cmbOrderOrigin.Items.Add(NodeName(centers[i]));
            _cmbTripOrigin.Items.Add(NodeName(centers[i]));
        }
        RefreshDeliveryPointItems();
    }

    private Control BuildCatalogCard()
    {
        Card card = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };

        // Como máximo tres franjas sobre la tabla: acciones, filtros y (solo si hay un mensaje) resultado.
        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < t.RowCount - 1; i++)
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        t.Controls.Add(BuildActionBar(), 0, 0);
        _lblNext = new Label
        {
            Dock = DockStyle.Top, AutoSize = false, Height = UiMetrics.NextLabelHeight, AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink, Font = Theme.Small,
            Margin = new Padding(0, 0, 0, 4), AccessibleName = "Siguiente pedido en la cola del origen"
        };
        t.Controls.Add(_lblNext, 0, 1);
        t.Controls.Add(BuildFilterStrip(), 0, 2);
        t.Controls.Add(BuildResultStrip(), 0, 3);

        _dgvOrders = new DataGridView { Dock = DockStyle.Fill };
        StyleGrid(_dgvOrders);
        _dgvOrders.MultiSelect = true;
        _dgvOrders.RowTemplate.Height = UiMetrics.OrderRowHeight;
        _dgvOrders.Columns.Add(Column("ColOrderId",  "Pedido", UiMetrics.OrderIdColumnWeight, right: true, sortable: true, minWidth: UiMetrics.OrderIdColumnMinWidth));
        _dgvOrders.Columns.Add(Column("ColTurn",     "Turno", UiMetrics.TurnColumnWeight, right: true, sortable: true, minWidth: UiMetrics.TurnColumnMinWidth));
        _dgvOrders.Columns.Add(Column("ColCustomer", "Cliente", UiMetrics.CustomerColumnWeight, sortable: true));
        _dgvOrders.Columns.Add(Column("ColTracking", "Guía", UiMetrics.TrackingColumnWeight, font: Theme.Mono));
        _dgvOrders.Columns.Add(Column("ColWeight",   "Peso (kg)", UiMetrics.WeightColumnWeight, right: true, sortable: true, minWidth: UiMetrics.WeightColumnMinWidth));
        _dgvOrders.Columns.Add(Column("ColPriority", "Prioridad", UiMetrics.PriorityColumnWeight, sortable: true));
        _dgvOrders.Columns.Add(Column("ColDestination", "Destino", UiMetrics.DestinationColumnWeight));
        _dgvOrders.Columns.Add(Column("ColVehicle",  "Vehículo", UiMetrics.VehicleColumnWeight));
        _dgvOrders.Columns.Add(Column("ColStatus",   "Estado", UiMetrics.StatusColumnWeight, sortable: true));
        _dgvOrders.Columns["ColTurn"]!.HeaderCell.ToolTipText =
            "Posición del pedido pendiente en el orden de salida de la cola (1 = el siguiente).";
        _dgvOrders.Columns["ColWeight"]!.HeaderCell.ToolTipText =
            $"★ = carga especial ({AppConfig.SpecialLoadMinWeightKg:0} kg o más): sale antes que las demás de su prioridad.";
        _highlightTimer.Tick += (_, _) => ClearHighlight();
        _dgvOrders.CellPainting += (_, e) => PaintChip(e, 5, 8);
        _dgvOrders.ColumnHeaderMouseClick += DgvOrders_HeaderClick;
        _dgvOrders.SelectionChanged += (_, _) => UpdateDeliverButton();
        _dgvOrders.CellToolTipTextNeeded += (_, e) =>
        {
            if (e.RowIndex >= 0 && _dgvOrders.Rows[e.RowIndex].Tag is string tip) e.ToolTipText = tip;
        };

        // Clic derecho: selecciona la fila y abre el menú con las mismas reglas de habilitación que los botones
        _menuOrder = new ContextMenuStrip { ShowItemToolTips = true };
        _miDeliver = new ToolStripMenuItem("Confirmar entrega");
        _miCancel  = new ToolStripMenuItem("Cancelar");
        _miDeliver.Click += BtnDeliver_Click;
        _miCancel.Click  += BtnCancelOrder_Click;
        _menuOrder.Items.Add(_miDeliver);
        _menuOrder.Items.Add(_miCancel);
        _menuOrder.Opening += (_, e) =>
        {
            if (SelectedOrderIds().Length == 0) { e.Cancel = true; return; }
            UpdateDeliverButton();
        };
        _dgvOrders.ContextMenuStrip = _menuOrder;
        _dgvOrders.CellMouseDown += (_, e) =>
        {
            // El clic derecho sobre una fila ya seleccionada conserva la selección múltiple
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || _dgvOrders.Rows[e.RowIndex].Selected) return;
            SelectRow(e.RowIndex);
        };

        _lblOrdersEmpty = AttachEmptyState(_dgvOrders,
            "Aún no hay pedidos.\r\nRegistre el primero con el botón + Nuevo envío.");
        t.Controls.Add(_dgvOrders, 0, 4);

        card.Controls.Add(t);
        return card;
    }

    /// <summary>
    /// Franja de mensajes de una sola línea entre los filtros y la tabla: icono y color según el tono, el texto
    /// (si es largo termina en «…» y el ToolTip lo muestra completo) y una «x» para cerrarla. Está oculta mientras
    /// no haya un mensaje.
    /// </summary>
    private Control BuildResultStrip()
    {
        TableLayoutPanel strip = new()
        {
            Dock = DockStyle.Top, ColumnCount = 3, RowCount = 1, Height = UiMetrics.BannerHeight, Visible = false,
            Margin = new Padding(0, 0, 0, 6), Padding = new Padding(10, 0, 4, 0),
            AccessibleName = "Resultado de la última acción", AccessibleRole = AccessibleRole.Alert
        };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.BannerIconWidth));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.BannerCloseWidth));
        strip.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _resultIcon = new Label
        {
            Dock = DockStyle.Fill, Font = Theme.BannerIcon, TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        };
        _resultText = new Label
        {
            Dock = DockStyle.Fill, AutoSize = false, AutoEllipsis = true, Font = Theme.Body,
            TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty
        };

        Button close = new()
        {
            Text = "✕", Size = new Size(UiMetrics.BannerCloseButtonSize, UiMetrics.BannerCloseButtonSize), FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
            Font = Theme.BannerClose, Anchor = AnchorStyles.None, Margin = Padding.Empty,
            UseVisualStyleBackColor = false, AccessibleName = "Cerrar el mensaje de resultado"
        };
        close.FlatAppearance.BorderSize = 0;
        close.Click += (_, _) => HideResult();
        _tips.SetToolTip(close, "Cerrar este mensaje");

        strip.Controls.Add(_resultIcon, 0, 0);
        strip.Controls.Add(_resultText, 1, 0);
        strip.Controls.Add(close, 2, 0);
        _resultStrip = strip;
        return strip;
    }

    /// <summary>
    /// Franja de filtros: chips de estado (Todos, Pendiente, Asignado, En ruta, Entregado, Cancelado), que son el
    /// único filtro de estado y muestran su conteo; dos chips pequeños de prioridad al final; y «Mostrando X de Y»
    /// a la derecha.
    /// </summary>
    private Control BuildFilterStrip()
    {
        TableLayoutPanel strip = new()
        {
            Dock = DockStyle.Top, ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = Padding.Empty
        };
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        strip.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        FlowLayoutPanel flow = new()
        {
            Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Margin = new Padding(0, 0, 0, 6)
        };

        for (int i = 0; i < _flowButtons.Length; i++)
        {
            OrderStatus? status = i == 0 ? null : FlowStatuses[i - 1];
            string name = status is null ? "Todos" : Theme.StatusText(status.Value);
            Button b = NewChip(name, 28, Theme.Semibold);
            b.AccessibleName = status is null ? "Mostrar todos los estados" : $"Filtrar por {name.ToLower()}";
            b.Click += (_, _) => SetStatusFilter(status);
            _flowButtons[i] = b;
            flow.Controls.Add(b);
        }

        Panel gap = new() { Size = new Size(1, UiMetrics.FilterSeparatorHeight), BackColor = Theme.Line, Margin = new Padding(8, 3, 14, 3) };
        flow.Controls.Add(gap);

        ShipmentPriority[] priorities = { ShipmentPriority.Express, ShipmentPriority.Standard };
        for (int i = 0; i < priorities.Length; i++)
        {
            ShipmentPriority priority = priorities[i];
            Button b = NewChip(Theme.PriorityText(priority), 24, Theme.SmallBold);
            b.AccessibleName = $"Filtrar por prioridad {Theme.PriorityText(priority).ToLower()}";
            b.Margin = new Padding(0, 2, 6, 0);
            b.Click += (_, _) => TogglePriorityFilter(priority);
            _priorityChips[i] = b;
            flow.Controls.Add(b);
        }
        strip.Controls.Add(flow, 0, 0);

        _lblShowing = new Label
        {
            AutoSize = true, TextAlign = ContentAlignment.MiddleRight, ForeColor = Theme.Muted, Font = Theme.Body,
            Anchor = AnchorStyles.Right, Margin = new Padding(8, 0, 0, 6)
        };
        strip.Controls.Add(_lblShowing, 1, 0);
        return strip;
    }

    /// <summary>Botón en forma de chip, del ancho de su texto.</summary>
    private static Button NewChip(string text, int height, Font font) => new()
    {
        Text = text, FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false, Font = font, Cursor = Cursors.Hand,
        AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, height),
        Padding = new Padding(6, 0, 6, 0), Margin = new Padding(0, 0, 6, 0)
    };

    /// <summary>
    /// Franja de acciones en un solo renglón, en el orden del flujo: [Asignar siguiente] «Siguiente: …» |
    /// Vehículo [combo] (n asignados) [Salida] | [Entregar] [Cancelar] | [Deshacer]. Los textos cortos tienen el
    /// nombre completo en su ToolTip. La etiqueta «Siguiente» absorbe el ancho que sobre y se acorta con «…».
    /// </summary>
    private Control BuildActionBar()
    {
        TableLayoutPanel bar = new()
        {
            Dock = DockStyle.Top, ColumnCount = 0, RowCount = 1, Height = UiMetrics.ActionBarHeight, Margin = new Padding(0, 0, 0, 6)
        };
        bar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        void Add(Control c, SizeType type, float width)
        {
            bar.ColumnStyles.Add(new ColumnStyle(type, width));
            bar.ColumnCount++;
            bar.Controls.Add(c, bar.ColumnCount - 1, 0);
        }

        Label BarCaption(string text) => new()
        {
            Text = text, AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Ink, Font = Theme.SmallBold, Margin = Padding.Empty
        };

        Add(BarCaption("Origen"), SizeType.Absolute, UiMetrics.OriginCaptionWidth);
        _cmbTripOrigin = NewCombo();
        foreach (int center in _service.GetDistributionCenters()) _cmbTripOrigin.Items.Add(NodeName(center));
        _cmbTripOrigin.SelectedIndex = 0;
        _cmbTripOrigin.AccessibleName = "Origen del viaje";
        _cmbTripOrigin.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbTripOrigin.Margin = new Padding(0, 0, 8, 0);
        _cmbTripOrigin.SelectedIndexChanged += (_, _) => ChangeTripOrigin();
        Add(_cmbTripOrigin, SizeType.Absolute, UiMetrics.CenterComboWidth);

        Add(BarCaption("Vehículo"), SizeType.Absolute, UiMetrics.VehicleCaptionWidth);
        _cmbVehicle = NewCombo();
        _cmbVehicle.AccessibleName = "Vehículo";
        _cmbVehicle.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        _cmbVehicle.Margin = new Padding(0, 0, 6, 0);
        _cmbVehicle.DropDownWidth = UiMetrics.VehicleDropDownWidth;
        _cmbVehicle.SelectedIndexChanged += (_, _) => { if (!_refreshingVehicleCombo) UpdateTripButtons(); };
        Add(_cmbVehicle, SizeType.Absolute, UiMetrics.VehicleComboWidth);

        _lblVehicleLoad = new Label
        {
            AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Muted, Font = Theme.Small, Margin = Padding.Empty
        };
        Add(_lblVehicleLoad, SizeType.Absolute, UiMetrics.VehicleLoadWidth);

        _btnAssign = NewButton("Asignar viaje", ButtonKind.Primary, UiMetrics.AssignButtonWidth, UiMetrics.ActionButtonHeight);
        _btnAssign.Anchor = AnchorStyles.Left;
        _btnAssign.Click += BtnAssign_Click;
        Add(_btnAssign, SizeType.Absolute, UiMetrics.AssignSlotWidth);

        _btnDepart = NewButton("Salida", ButtonKind.Outline, UiMetrics.DepartButtonWidth, UiMetrics.ActionButtonHeight);
        _btnDepart.Anchor = AnchorStyles.Left;
        _btnDepart.AccessibleName = "Salida del vehículo";
        _btnDepart.Click += BtnDepart_Click;
        Add(_btnDepart, SizeType.Absolute, UiMetrics.DepartSlotWidth);
        Add(NewBarSeparator(), SizeType.AutoSize, 0);

        _btnDeliver = NewButton("Entregar", ButtonKind.Outline, UiMetrics.DeliverButtonWidth, UiMetrics.ActionButtonHeight);
        _btnDeliver.Anchor = AnchorStyles.Left;
        _btnDeliver.AccessibleName = "Confirmar entrega";
        _btnDeliver.Click += BtnDeliver_Click;
        Add(_btnDeliver, SizeType.Absolute, UiMetrics.DeliverSlotWidth);
        _btnCancelOrder = NewButton("Cancelar", ButtonKind.Outline, UiMetrics.CancelButtonWidth, UiMetrics.ActionButtonHeight);
        _btnCancelOrder.Anchor = AnchorStyles.Left;
        _btnCancelOrder.AccessibleName = "Cancelar pedidos";
        _btnCancelOrder.Click += BtnCancelOrder_Click;
        Add(_btnCancelOrder, SizeType.Absolute, UiMetrics.CancelSlotWidth);
        Add(NewBarSeparator(), SizeType.AutoSize, 0);

        _btnUndo = NewButton("Deshacer", ButtonKind.Outline, UiMetrics.UndoButtonWidth, UiMetrics.ActionButtonHeight);
        _btnUndo.Anchor = AnchorStyles.Left;
        _btnUndo.Margin = Padding.Empty;
        _btnUndo.Click += BtnUndo_Click;
        Add(_btnUndo, SizeType.Absolute, UiMetrics.UndoSlotWidth);
        Add(new Panel { Size = Size.Empty }, SizeType.Percent, 100);   // absorbe el ancho sobrante

        HookDisabledTips(bar);
        return bar;
    }

    /// <summary>Separador vertical entre los grupos de una barra de acciones.</summary>
    private static Control NewBarSeparator() => new Panel
    {
        Size = new Size(1, UiMetrics.ActionSeparatorHeight), BackColor = Theme.Line, Margin = new Padding(4, 7, 10, 7), Anchor = AnchorStyles.None
    };

    /// <summary>
    /// Los controles deshabilitados no reciben el ratón, así que su ToolTip no aparece solo:
    /// el contenedor lo muestra al pasar el cursor sobre ellos.
    /// </summary>
    private void HookDisabledTips(Control container)
    {
        Control? lastTipped = null;
        container.MouseMove += (_, e) =>
        {
            Control? child = container.GetChildAtPoint(e.Location);
            if (child is not null && !child.Enabled && !string.IsNullOrEmpty(_tips.GetToolTip(child)))
            {
                if (!ReferenceEquals(lastTipped, child))
                {
                    lastTipped = child;
                    _tips.Show(_tips.GetToolTip(child), container, child.Left, child.Bottom + 2, UiMetrics.DisabledTipMs);
                }
            }
            else if (lastTipped is not null)
            {
                lastTipped = null;
                _tips.Hide(container);
            }
        };
        container.MouseLeave += (_, _) => { lastTipped = null; _tips.Hide(container); };
    }
}
