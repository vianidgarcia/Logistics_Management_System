using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.UI;

// Página 1, tabla de pedidos (filtros, orden, selección, resaltado y refrescos de estado).
public sealed partial class MainForm
{
    /// <summary>Un clic en un chip de estado filtra por él; «Todos» quita el filtro de estado.</summary>
    private void SetStatusFilter(OrderStatus? status)
    {
        _statusFilter = status;
        HideResult();
        RefreshOrdersGrid();
    }

    /// <summary>Un clic en un chip de prioridad la filtra; otro clic sobre el activo la quita.</summary>
    private void TogglePriorityFilter(ShipmentPriority priority)
    {
        _priorityFilter = _priorityFilter == priority ? null : priority;
        HideResult();
        RefreshOrdersGrid();
    }

    private OrderStatus? SelectedStatusFilter() => _statusFilter;

    private ShipmentPriority? SelectedPriorityFilter() => _priorityFilter;

    /// <summary>Un clic en el encabezado ordena por esa columna; otro clic invierte el sentido.</summary>
    private void DgvOrders_HeaderClick(object? sender, DataGridViewCellMouseEventArgs e)
    {
        OrderSortCriteria? clicked = _dgvOrders.Columns[e.ColumnIndex].Name switch
        {
            "ColOrderId"  => OrderSortCriteria.OrderId,
            "ColCustomer" => OrderSortCriteria.CustomerName,
            "ColWeight"   => OrderSortCriteria.TotalWeight,
            "ColPriority" => OrderSortCriteria.Priority,
            "ColStatus"   => OrderSortCriteria.Status,
            "ColTurn"     => OrderSortCriteria.DispatchTurn,
            _             => null
        };
        if (clicked is null) return;

        _sortDescending = _sortCriteria == clicked.Value && !_sortDescending;
        _sortCriteria   = clicked.Value;
        HideResult();
        RefreshOrdersGrid();
    }

    private void UpdateSortGlyphs()
    {
        foreach (DataGridViewColumn col in _dgvOrders.Columns)
            col.HeaderCell.SortGlyphDirection = SortOrder.None;

        string? name = _sortCriteria switch
        {
            OrderSortCriteria.OrderId      => "ColOrderId",
            OrderSortCriteria.CustomerName => "ColCustomer",
            OrderSortCriteria.TotalWeight  => "ColWeight",
            OrderSortCriteria.Priority     => "ColPriority",
            OrderSortCriteria.Status       => "ColStatus",
            OrderSortCriteria.DispatchTurn => "ColTurn",
            _                              => null
        };
        DataGridViewColumn? active = name is null ? null : _dgvOrders.Columns[name];
        if (active is not null)
            active.HeaderCell.SortGlyphDirection = _sortDescending ? SortOrder.Descending : SortOrder.Ascending;
    }

    private int FindOrderRow(int orderId)
    {
        for (int i = 0; i < _dgvOrders.Rows.Count; i++)
            if (_dgvOrders.Rows[i].Cells[0].Value is int id && id == orderId) return i;
        return -1;
    }

    /// <summary>Selecciona solo esa fila.</summary>
    private void SelectRow(int rowIndex)
    {
        _dgvOrders.ClearSelection();
        _dgvOrders.CurrentCell = _dgvOrders.Rows[rowIndex].Cells[1];
        _dgvOrders.Rows[rowIndex].Selected = true;
    }

    private void ScrollToRow(int rowIndex)
    {
        if (_dgvOrders.Rows[rowIndex].Displayed) return;
        try { _dgvOrders.FirstDisplayedScrollingRowIndex = Math.Max(0, rowIndex - 2); }
        catch (InvalidOperationException) { /* la tabla aún no se puede desplazar (página oculta) */ }
    }

    /// <summary>Pinta con un color suave las filas de los pedidos afectados por la última acción.</summary>
    private void ApplyHighlight()
    {
        foreach (DataGridViewRow row in _dgvOrders.Rows)
        {
            bool on = row.Cells[0].Value is int id && Array.IndexOf(_highlightIds, id) >= 0;
            row.DefaultCellStyle.BackColor = on ? Theme.HighlightBack : Color.Empty;
            row.DefaultCellStyle.SelectionBackColor = on ? Theme.HighlightSelected : Color.Empty;
        }
    }

    private void ClearHighlight()
    {
        _highlightTimer.Stop();
        _highlightIds = Array.Empty<int>();
        ApplyHighlight();
    }

    private int[] SelectedOrderIds()
    {
        int[] ids = new int[_dgvOrders.SelectedRows.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = (int)_dgvOrders.SelectedRows[i].Cells[0].Value!;
        return ids;
    }

    private void RefreshOrdersGrid()
    {
        _dgvOrders.SuspendLayout();
        try
        {
            int[] selectedIds = SelectedOrderIds();
            _dgvOrders.Rows.Clear();
            var (orders, count) = _service.GetOrdersView(SelectedStatusFilter(), SelectedPriorityFilter(),
                                                         _sortCriteria, _sortDescending);

            int origin = TripOrigin;
            bool[] reachable = _service.GetReachability(origin);
            int shown = 0, total = 0;
            for (int i = 0; i < count; i++)
            {
                var order = orders[i];
                if (order.OriginNodeId != origin) continue;
                shown++;
                bool hasPackage = order.PackageCount > 0;
                int rowIndex = _dgvOrders.Rows.Add(
                    order.OrderId,
                    order.DispatchTurn == 0 ? "—"
                        : order.DispatchTurn + (order.DestinationNodeId >= 0 && order.DestinationNodeId < reachable.Length &&
                                                !reachable[order.DestinationNodeId] ? " ⚠" : string.Empty),
                    order.Customer.FullName,
                    hasPackage ? order.Packages[0].TrackingNumber : "—",
                    hasPackage ? $"{order.Packages[0].WeightKg:F2}" +
                        (DispatchOrderKey.IsSpecialLoad(order) ? " ★" : string.Empty) : "—",
                    Theme.PriorityText(order.Priority),
                    _service.FindDeliveryPoint(order.DestinationNodeId)?.Name ?? "—",
                    order.AssignedVehicle?.VehicleId ?? "—",
                    Theme.StatusText(order.Status));
                // La fecha de registro ya no ocupa una columna: se ve al pasar el cursor sobre la fila
                _dgvOrders.Rows[rowIndex].Tag = $"Registrado: {order.CreatedAt:dd/MM/yyyy HH:mm}";
            }

            // Conserva la selección de las filas que sigan visibles; sin selección previa no se marca ninguna.
            _dgvOrders.ClearSelection();
            foreach (DataGridViewRow row in _dgvOrders.Rows)
                if (row.Cells[0].Value is int id && Array.IndexOf(selectedIds, id) >= 0) row.Selected = true;

            var (all, allCount) = _service.GetAllOrders();
            for (int i = 0; i < allCount; i++)
                if (all[i].OriginNodeId == origin) total++;
            bool filtered = SelectedStatusFilter() is not null || SelectedPriorityFilter() is not null;
            _lblOrdersEmpty.Text = filtered && total > 0
                ? "Ningún pedido coincide con los filtros.\r\nElija «Todos» en los estados o quite el filtro de prioridad."
                : $"No hay pedidos de {NodeName(origin)}.\r\nRegistre uno con el botón + Nuevo envío.";
            _lblOrdersEmpty.Visible = shown == 0;
            _lblShowing.Text = total == 0 ? string.Empty : $"Mostrando {shown} de {total}";
            UpdateSortGlyphs();
            ApplyHighlight();
            UpdateFlowStrip(_service.QueuedOrderCount);
        }
        finally
        {
            _dgvOrders.ResumeLayout();
        }
        RefreshSummary();
    }

    /// <summary>
    /// Actualiza la franja de flujo, el resumen lateral y los botones contextuales: cada uno queda
    /// habilitado solo si tiene efecto, y deshabilitado explica el motivo.
    /// </summary>
    private void UpdateQueueStatus()
    {
        int queued = _service.QueuedOrderCount;
        RefreshVehicleCombo();
        RefreshFleetPanel();

        AuditRecord? last = _service.PeekLastAction();
        SetAvailability(_btnUndo, last is not null,
            last is null ? string.Empty : last.DescribePendingUndo(),
            "No hay acciones en el historial para deshacer.");
        UpdateNextLabel();

        UpdateFlowStrip(queued);
        RefreshActiveRouteCombo();
        UpdateDeliverButton();
        RefreshSummary();
    }

    /// <summary>Muestra quién sigue en la cola: «Siguiente: #4 · Express · Punto D · 12 kg», o «Cola vacía».</summary>
    private void UpdateNextLabel()
    {
        Order? next = _service.PeekNextPending(TripOrigin);
        if (next is null)
        {
            _lblNext.Text = $"Cola de {NodeName(TripOrigin)} vacía";
            _lblNext.ForeColor = Theme.Muted;
            return;
        }

        string destination = _service.FindDeliveryPoint(next.DestinationNodeId)?.Name ?? "—";
        string text = $"Siguiente en {NodeName(TripOrigin)}: #{next.OrderId} · {Theme.PriorityText(next.Priority)} · {destination} · " +
                      $"{next.TotalWeightKg():0.##} kg" +
                      (DispatchOrderKey.IsSpecialLoad(next) ? " · Especial" : string.Empty);
        bool noRoute = !_service.GetReachability(TripOrigin)[next.DestinationNodeId];
        _lblNext.Text = noRoute ? text + " · sin camino: se omitirá" : text;
        _lblNext.ForeColor = noRoute ? Theme.Warn : Theme.Ink;
    }

    /// <summary>Pedidos del origen elegido en el estado indicado (o todos). O(n).</summary>
    private int CountAtOrigin(OrderStatus? status)
    {
        var (orders, count) = _service.GetAllOrders();
        int origin = TripOrigin, total = 0;
        for (int i = 0; i < count; i++)
            if (orders[i].OriginNodeId == origin && (status is null || orders[i].Status == status)) total++;
        return total;
    }

    private void UpdateFlowStrip(int queued)
    {
        OrderStatus? active = SelectedStatusFilter();
        for (int i = 0; i < _flowButtons.Length; i++)
        {
            OrderStatus? status = i == 0 ? null : FlowStatuses[i - 1];
            string name = status is null ? "Todos" : Theme.StatusText(status.Value);
            int count = CountAtOrigin(status);
            Button b = _flowButtons[i];
            b.Text = $"{name} ({count})";
            StyleChip(b, active == status, Theme.Chip(status is null ? "En ruta" : name));
            b.AccessibleDescription = active == status ? "Filtro activo" : string.Empty;
        }

        ShipmentPriority[] priorities = { ShipmentPriority.Express, ShipmentPriority.Standard };
        for (int i = 0; i < priorities.Length; i++)
        {
            bool isActive = SelectedPriorityFilter() == priorities[i];
            StyleChip(_priorityChips[i], isActive, Theme.Chip(Theme.PriorityText(priorities[i])));
            _priorityChips[i].AccessibleDescription = isActive ? "Filtro activo" : string.Empty;
            _tips.SetToolTip(_priorityChips[i], isActive
                ? "Filtro de prioridad activo. Clic para quitarlo."
                : $"Mostrar solo los envíos {Theme.PriorityText(priorities[i]).ToLower()}. Combina con el filtro de estado.");
        }

        int inReception = _service.ReceptionBufferCount;
        _tips.SetToolTip(_flowButtons[0], "Todos los pedidos, sin filtrar por estado.");
        _tips.SetToolTip(_flowButtons[1],
            $"{queued} en la cola de asignación ({inReception} aún en el buffer de recepción). Clic para filtrar.");
        _tips.SetToolTip(_flowButtons[2], "Pedidos cargados en un vehículo que todavía no sale. Clic para filtrar.");
        _tips.SetToolTip(_flowButtons[3], "Pedidos en camino con su vehículo. Clic para filtrar.");
        _tips.SetToolTip(_flowButtons[4], "Pedidos ya entregados. Clic para filtrar.");
        _tips.SetToolTip(_flowButtons[5], "Pedidos cancelados. Clic para filtrar.");
    }

    /// <summary>Aspecto de un chip de filtro: relleno y borde de su color si está activo; blanco con borde gris si no.</summary>
    private static void StyleChip(Button b, bool active, (Color Back, Color Fore) colors)
    {
        b.BackColor = active ? colors.Back : Theme.Card;
        b.ForeColor = active ? colors.Fore : Theme.Ink;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.BorderColor = active ? colors.Fore : Theme.Line;
        b.FlatAppearance.MouseOverBackColor = active ? colors.Back : Theme.ButtonHover;
        b.FlatAppearance.MouseDownBackColor = b.FlatAppearance.MouseOverBackColor;
    }
}
