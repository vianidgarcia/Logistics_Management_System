using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Services;
using Logistics_Management_System.UI.Controls;

namespace Logistics_Management_System.UI;

// Página 4: contenido actual de cada estructura de datos (solo lectura).
// La explicación de por qué existe cada una vive aquí, para no recargar las páginas de trabajo.
public sealed partial class MainForm
{
    

    private ListBox _lstReception = null!;
    private Label   _lblReceptionMeta = null!;
    private Label   _lblBufferNote = null!;
    private ComboBox _cmbBufferKind = null!;
    private bool    _syncingBufferKind;
    private ListBox _lstQueue = null!;
    private Label   _lblAuditTop = null!;
    private Label   _lblExpress = null!;
    private Label   _lblStandard = null!;
    private ListBox _lstAudit = null!;
    private Label   _lblAuditMeta = null!;
    private Label[] _fleetLabels = Array.Empty<Label>();
    private LoadBar[] _fleetBars = Array.Empty<LoadBar>();
    private Label   _lblAvlHeight = null!;
    private Label   _lblAvlInfo = null!;
    private TextBox _txtCompare = null!;
    private Button  _btnCompare = null!;
    private Label   _lblCompareResult = null!;

    private Control BuildStructuresPage()
    {
        Panel page = new();
        TableLayoutPanel body = NewPageBody(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(NewPageHeader("Estructuras",
            "Contenido actual de cada estructura de datos y por qué se usa."), 0, 0);

        TableLayoutPanel grid = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 2, Margin = Padding.Empty };
        for (int i = 0; i < 3; i++) grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        grid.Controls.Add(BuildReceptionCard(), 0, 0);
        grid.Controls.Add(BuildPriorityCard(), 0, 1);
        Control audit = BuildAuditCard();
        grid.Controls.Add(audit, 1, 0);
        grid.SetRowSpan(audit, 2);
        grid.Controls.Add(BuildFleetCard(), 2, 0);
        grid.Controls.Add(BuildIndexCard(), 2, 1);

        body.Controls.Add(grid, 0, 1);
        page.Controls.Add(body);
        return page;
    }

    /// <summary>Tarjeta con título, una línea que explica la estructura y el contenido.</summary>
    private static Card StructureCard(string title, string why, Control content)
    {
        Card card = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 14, 14) };
        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureTitleHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureWhyHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        t.Controls.Add(NewCardTitle(title), 0, 0);
        t.Controls.Add(new Label
        {
            Text = why, Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.Muted,
            Margin = Padding.Empty
        }, 0, 1);
        content.Dock = DockStyle.Fill;
        t.Controls.Add(content, 0, 2);

        card.Controls.Add(t);
        return card;
    }

    private static ListBox NewList() => new()
    {
        BorderStyle = BorderStyle.None, Font = Theme.Mono, IntegralHeight = false,
        BackColor = Theme.StripeBack, ForeColor = Theme.Ink
    };

    private static Label NewMeta() => new()
    {
        Dock = DockStyle.Bottom, Height = UiMetrics.MetaHeight, Font = Theme.SmallBold, ForeColor = Theme.Ink,
        TextAlign = ContentAlignment.BottomLeft
    };

    private static Control WithMeta(Control main, Label meta, Label? above = null, Control? top = null)
    {
        Panel p = new() { Margin = Padding.Empty };
        main.Dock = DockStyle.Fill;
        p.Controls.Add(main);
        if (above is not null) p.Controls.Add(above);   // queda justo encima de meta
        p.Controls.Add(meta);
        if (top is not null) p.Controls.Add(top);       // el último agregado queda arriba
        return p;
    }

    private Control BuildReceptionCard()
    {
        _lstReception = NewList();
        _lblReceptionMeta = NewMeta();
        _lblReceptionMeta.Height = UiMetrics.ReceptionMetaHeight;
        _lblBufferNote = new Label
        {
            Dock = DockStyle.Bottom, Height = UiMetrics.BufferNoteHeight, Font = Theme.Small, ForeColor = Theme.Muted
        };

        _cmbBufferKind = NewCombo();
        _cmbBufferKind.Items.Add($"Estático (cola circular, {_service.DefaultReceptionCapacity})");
        _cmbBufferKind.Items.Add("Dinámico (cola enlazada)");
        _cmbBufferKind.Dock = DockStyle.Top;
        _cmbBufferKind.AccessibleName = "Implementación del buffer de recepción";
        _cmbBufferKind.SelectedIndex = 0;
        _cmbBufferKind.SelectedIndexChanged += CmbBufferKind_Changed;
        _tips.SetToolTip(_cmbBufferKind, "Cambia la implementación del buffer; los pedidos en espera se migran en orden FIFO.");

        return StructureCard("Buffer de recepción",
            "Cola FIFO con O(1) por operación. Estática: arreglo circular de capacidad fija. Dinámica: nodos enlazados " +
            "sin tope. Al llenarse (o al asignar) se vacía hacia la cola de prioridad.",
            WithMeta(_lstReception, _lblReceptionMeta, _lblBufferNote, _cmbBufferKind));
    }

    private Control BuildPriorityCard()
    {
        _lblExpress  = new Label { Font = Theme.Figure, ForeColor = Theme.Warn, AutoSize = true, Text = "0" };
        _lblStandard = new Label { Font = Theme.Figure, ForeColor = Theme.Ink,  AutoSize = true, Text = "0" };

        TableLayoutPanel t = new() { ColumnCount = 2, RowCount = 3, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureFigureRowHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureCaptionRowHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.Controls.Add(_lblExpress, 0, 0);
        t.Controls.Add(_lblStandard, 1, 0);
        t.Controls.Add(new Label { Text = "Express", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true }, 0, 1);
        t.Controls.Add(new Label { Text = "Estándar", Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = true }, 1, 1);
        _lstQueue = NewList();
        _lstQueue.Dock = DockStyle.Fill;
        t.Controls.Add(_lstQueue, 0, 2);
        t.SetColumnSpan(_lstQueue, 2);

        return StructureCard("Cola de prioridad",
            "Montículo binario mínimo: todo envío Express sale antes que uno Estándar y, a igual prioridad, la carga especial (★). " +
            $"Insertar y extraer cuestan O(log n). Pedidos en espera y los primeros {UiMetrics.DispatchPreviewCount} en orden de salida:", t);
    }

    private Control BuildAuditCard()
    {
        _lstAudit = NewList();
        _lblAuditMeta = NewMeta();
        _lblAuditTop = new Label
        {
            Dock = DockStyle.Bottom, Height = UiMetrics.AuditTopHeight, Font = Theme.Small, ForeColor = Theme.Ink, Padding = new Padding(0, 6, 0, 0)
        };
        return StructureCard("Pila de auditoría",
            "Pila LIFO con nodos enlazados. Cada registro o asignación se apila; revertir siempre deshace " +
            "el más reciente (la cima), en O(1).",
            WithMeta(_lstAudit, _lblAuditMeta, _lblAuditTop));
    }

    private Control BuildFleetCard()
    {
        int vehicles = _service.Fleet.Count;
        _fleetLabels = new Label[vehicles];
        _fleetBars   = new LoadBar[vehicles];

        TableLayoutPanel t = new() { ColumnCount = 1, RowCount = vehicles, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int i = 0; i < vehicles; i++)
        {
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / vehicles));
            Panel row = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
            _fleetLabels[i] = new Label { Dock = DockStyle.Top, Height = UiMetrics.FleetLabelHeight, Font = Theme.Body, ForeColor = Theme.Ink, AutoEllipsis = true };
            _fleetBars[i]   = new LoadBar { Dock = DockStyle.Top, Height = UiMetrics.LoadBarHeight, BackColor = Theme.Card };
            row.Controls.Add(new Panel { Dock = DockStyle.Top, Height = UiMetrics.FleetRowGap });
            row.Controls.Add(_fleetBars[i]);
            row.Controls.Add(_fleetLabels[i]);
            t.Controls.Add(row, 0, i);
        }

        return StructureCard("Flota",
            "Un viaje carga en el vehículo elegido los pedidos que están en el camino al más urgente de su centro.", t);
    }

    private Control BuildIndexCard()
    {
        _lblAvlHeight = new Label { Font = Theme.Figure, ForeColor = Theme.Primary, AutoSize = true, Text = "0" };
        _lblAvlInfo   = new Label
        {
            Font = Theme.Small, ForeColor = Theme.Muted, AutoSize = false, Dock = DockStyle.Fill
        };

        _txtCompare = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Guía a comparar", Font = Theme.Body, Margin = new Padding(0, 2, 6, 2) };
        _btnCompare = NewButton("Comparar con secuencial", ButtonKind.Outline, UiMetrics.CompareButtonWidth, UiMetrics.CompareButtonHeight);
        _btnCompare.Margin = Padding.Empty;
        _btnCompare.Click += BtnCompare_Click;
        _txtCompare.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; BtnCompare_Click(null, EventArgs.Empty); }
        };
        _tips.SetToolTip(_btnCompare, "Busca la guía en el AVL y de forma secuencial, y muestra cuántas comparaciones hizo cada uno.");
        _lblCompareResult = new Label
        {
            Font = Theme.Small, ForeColor = Theme.Ink, AutoSize = false, Dock = DockStyle.Fill,
            Text = "Escriba una guía para ver cuánto cuesta buscarla en el AVL frente a recorrer la lista."
        };

        TableLayoutPanel inputs = new() { ColumnCount = 2, RowCount = 1, Dock = DockStyle.Fill, Margin = Padding.Empty };
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        inputs.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        inputs.Controls.Add(_txtCompare, 0, 0);
        inputs.Controls.Add(_btnCompare, 1, 0);

        TableLayoutPanel t = new() { ColumnCount = 1, RowCount = 4, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureFigureRowHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureSearchRowHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.StructureButtonRowHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        t.Controls.Add(_lblAvlHeight, 0, 0);
        t.Controls.Add(_lblAvlInfo, 0, 1);
        t.Controls.Add(inputs, 0, 2);
        t.Controls.Add(_lblCompareResult, 0, 3);

        return StructureCard("Índice de guías (AVL)",
            "Árbol binario que se auto-balancea con rotaciones. Buscar, insertar y borrar cuestan O(log n) " +
            "aun con guías consecutivas.", t);
    }

    /// <summary>Compara el costo de buscar una guía en el AVL frente a la búsqueda secuencial.</summary>
    private void BtnCompare_Click(object? sender, EventArgs e)
    {
        string query = _txtCompare.Text.Trim().ToUpper();
        if (query.Length == 0)
        {
            _lblCompareResult.Text = "Escriba un número de guía y presione «Comparar con secuencial».";
            _txtCompare.Focus();
            return;
        }

        var (package, visited) = _service.SearchPackageWithTrace(query);
        var (sequential, _) = _service.CountSequentialSearchComparisons(query);
        string verdict = package is null ? $"La guía {query} no existe." : $"Guía {query} encontrada.";
        _lblCompareResult.Text = $"{verdict} AVL: {Plural(visited.Length, "comparación", "comparaciones")} " +
                                 $"(altura {_service.IndexHeight}). Secuencial: {Plural(sequential, "comparación", "comparaciones")} " +
                                 $"de {Plural(_service.IndexedPackageCount, "guía", "guías")}.";
    }

    private void RefreshStructures()
    {
        Order[] reception = _service.GetReceptionSnapshot();
        FillList(_lstReception, reception.Length, i =>
            $"#{reception[i].OrderId,-4} {reception[i].Packages[0].TrackingNumber,-9} {Theme.PriorityText(reception[i].Priority)}",
            "(vacío: todo pasó a la cola)");
        string capacity = _service.ReceptionBufferCapacity == int.MaxValue ? "sin tope"
                        : $"(máx. {_service.ReceptionBufferCapacity} por centro)";
        bool dynamic = _service.ReceptionKind == ReceptionBufferKind.Dynamic;
        _lblReceptionMeta.Text = $"{reception.Length} {capacity} · en uso: {_service.ReceptionBufferMemoryBytes:N0} B\r\n" +
            $"Estático {_service.EstimateReceptionMemoryBytes(ReceptionBufferKind.Static):N0} B · " +
            $"Dinámico {_service.EstimateReceptionMemoryBytes(ReceptionBufferKind.Dynamic):N0} B (estimado)";
        _syncingBufferKind = true;
        _cmbBufferKind.SelectedIndex = dynamic ? 1 : 0;
        _syncingBufferKind = false;

        (int express, int standard) = _service.GetPendingByPriority();
        _lblExpress.Text  = express.ToString();
        _lblStandard.Text = standard.ToString();
        Order[] dispatch = _service.GetDispatchOrder();
        _lstQueue.BeginUpdate();
        _lstQueue.Items.Clear();
        if (dispatch.Length == 0) _lstQueue.Items.Add("(vacía: no hay pedidos esperando)");
        for (int i = 0; i < Math.Min(UiMetrics.DispatchPreviewCount, dispatch.Length); i++)
        {
            Order o = dispatch[i];
            _lstQueue.Items.Add($"{i + 1,2}. #{o.OrderId,-4} {Theme.PriorityText(o.Priority)[..3]} " +
                                $"{_service.FindDeliveryPoint(o.DestinationNodeId)?.Name ?? "—"} ← {NodeName(o.OriginNodeId).Replace("Centro ", "")}" +
                                (DispatchOrderKey.IsSpecialLoad(o) ? " ★" : string.Empty));
        }
        if (dispatch.Length > 10) _lstQueue.Items.Add($"… y {dispatch.Length - 10} más");
        _lstQueue.EndUpdate();

        AuditRecord[] audit = _service.GetAuditSnapshot();
        FillList(_lstAudit, audit.Length, i =>
            (i == 0 ? "CIMA → " : "       ") + AuditLine(audit[i]), "(vacía: nada que revertir)");
        _lblAuditMeta.Text = audit.Length == 0 ? "Pila vacía" : $"{audit.Length} registros · la cima es el primero";
        _lblAuditTop.Text = audit.Length == 0
            ? "Nada que deshacer."
            : "Si se presiona Deshacer: " + audit[0].DescribePendingUndo();

        Fleet fleet = _service.Fleet;
        for (int i = 0; i < _fleetBars.Length; i++)
        {
            Vehicle v = fleet[i];
            double kg = v.CurrentWeightKg();
            // Renglón 1: carga; renglón 2: estado. Cada uno cabe en el ancho de la tarjeta.
            _fleetLabels[i].Text = $"{v.VehicleId} · {kg:F1} de {v.MaxWeightKg:F0} kg · " +
                                   $"{v.AssignedOrderCount} de {v.MaxOrderCount} pedidos\r\n" +
                                   (v.ActiveRoute is { } route
                                       ? $"En ruta · {Plural(route.Stops.Length, "parada", "paradas")} · " +
                                         $"{route.TotalDistanceKm:0.#} km · " +
                                         $"faltan {Plural(v.CountByStatus(OrderStatus.InTransit), "entrega", "entregas")}"
                                       : $"{VehicleStatusRules.NameOf(v.Status)} · {NodeName(v.CurrentNodeId)}");
            _fleetBars[i].Value = Math.Max(kg / v.MaxWeightKg, (double)v.AssignedOrderCount / v.MaxOrderCount);
        }

        int count = _service.IndexedPackageCount;
        _lblAvlHeight.Text = _service.IndexHeight.ToString();
        _lblAvlInfo.Text = count == 0
            ? "Aún no hay guías indexadas."
            : $"altura del árbol (la mínima posible con {count} guías es {_service.IndexMinimumHeight}). " +
              $"Buscar una guía cuesta como máximo {_service.IndexHeight} comparaciones.";
    }

    /// <summary>Cambia entre el buffer estático y el dinámico y muestra el resultado bajo el selector.</summary>
    private void CmbBufferKind_Changed(object? sender, EventArgs e)
    {
        if (_syncingBufferKind) return;

        ReceptionBufferKind kind = _cmbBufferKind.SelectedIndex == 1 ? ReceptionBufferKind.Dynamic : ReceptionBufferKind.Static;
        BufferSwitchResult result = _service.SwitchReceptionBuffer(kind);
        _lblBufferNote.Text = result.Message;
        _lblBufferNote.ForeColor = result.Success ? Theme.Success : Theme.Danger;
        ShowStatus(result.Message, result.Success ? Tone.Success : Tone.Warn);
        RefreshStructures();   // si se rechazó, el selector vuelve a la implementación en uso
    }

    /// <summary>Línea corta de la pila: "#14 Asignación → VEH-002".</summary>
    private static string AuditLine(AuditRecord record) => record.Action switch
    {
        _ when record.Items.Length > 0 => $"Lote de {record.Items.Length}: " + record.Action switch
        {
            Domain.Enums.AuditAction.OrderAssigned => $"asignación → {record.LoadedVehicle?.VehicleId}",
            Domain.Enums.AuditAction.OrderCancelled => "cancelación",
            _ => "entrega"
        },
        Domain.Enums.AuditAction.VehicleRelocated => $"{record.LoadedVehicle?.VehicleId} Reubicación",
        Domain.Enums.AuditAction.VehicleRepairChanged => $"{record.LoadedVehicle?.VehicleId} {record.Description}",
        Domain.Enums.AuditAction.OrderRegistered => $"#{record.OrderId,-4} Registro",
        Domain.Enums.AuditAction.OrderAssigned =>
            $"#{record.OrderId,-4} Asignación → {record.LoadedVehicle?.VehicleId ?? "sin vehículo"}",
        Domain.Enums.AuditAction.OrderCancelled =>
            $"#{record.OrderId,-4} Cancelación",
        Domain.Enums.AuditAction.VehicleDeparted =>
            $"{record.LoadedVehicle?.VehicleId} Salida ({record.Orders.Length} ped.)",
        Domain.Enums.AuditAction.OrderDelivered =>
            $"#{record.OrderId,-4} Entrega → {record.LoadedVehicle?.VehicleId ?? "sin vehículo"}",
        _ => $"#{record.OrderId,-4} {record.Description}"
    };

    private static void FillList(ListBox list, int total, Func<int, string> text, string emptyText)
    {
        list.BeginUpdate();
        list.Items.Clear();
        if (total == 0)
            list.Items.Add(emptyText);
        int shown = Math.Min(total, UiMetrics.MaxListedItems);
        for (int i = 0; i < shown; i++)
            list.Items.Add(text(i));
        if (total > shown)
            list.Items.Add($"… y {total - shown} más");
        list.EndUpdate();
    }
}
