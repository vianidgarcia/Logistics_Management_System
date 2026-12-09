using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.UI.Controls;

namespace Logistics_Management_System.UI;

// Página 1, panel de flota: estado y ubicación de cada vehículo, disponibles por centro, reparación y reubicación.
public sealed partial class MainForm
{
    private DataGridView _dgvFleet = null!;
    private Label _lblFleetCounts = null!;
    private ComboBox _cmbRelocate = null!;
    private Button _btnRelocate = null!;
    private Button _btnRepair = null!;
    private Control _fleetActions = null!;
    private int[] _centers = Array.Empty<int>();

    private string NodeName(int nodeId) => _service.LogisticsGraph.GetNode(nodeId).Name;

    private Control BuildDispatchFleetCard()
    {
        Card card = new() { Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 8), Margin = new Padding(0, 12, 0, 0) };
        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.FleetActionsWidth));
        t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.FleetTitleHeight));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _lblFleetCounts = new Label
        {
            Dock = DockStyle.Fill, Font = Theme.SmallBold, ForeColor = Theme.Ink,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Margin = Padding.Empty
        };
        t.Controls.Add(_lblFleetCounts, 0, 0);
        t.SetColumnSpan(_lblFleetCounts, 2);

        _dgvFleet = new DataGridView { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 12, 0), AccessibleName = "Flota" };
        StyleGrid(_dgvFleet);
        _dgvFleet.ColumnHeadersHeight = _dgvFleet.RowTemplate.Height = UiMetrics.FleetRowHeight;
        _dgvFleet.Columns.Add(Column("ColFleetId", "Vehículo", UiMetrics.FleetIdColumnWeight));
        _dgvFleet.Columns.Add(Column("ColFleetStatus", "Estado", UiMetrics.FleetStatusColumnWeight));
        _dgvFleet.Columns.Add(Column("ColFleetNode", "Ubicación", UiMetrics.FleetNodeColumnWeight));
        _dgvFleet.Columns.Add(Column("ColFleetLoad", "Carga", UiMetrics.FleetLoadColumnWeight));
        _dgvFleet.SelectionChanged += (_, _) => UpdateFleetActions();
        t.Controls.Add(_dgvFleet, 0, 1);

        FlowLayoutPanel actions = new()
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = true, Margin = Padding.Empty
        };
        actions.Controls.Add(new Label
        {
            Text = "Reubicar a", AutoSize = false, Size = new Size(UiMetrics.RelocateCaptionWidth, UiMetrics.ActionButtonHeight),
            TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Ink, Font = Theme.SmallBold, Margin = Padding.Empty
        });
        _centers = _service.GetDistributionCenters();
        _cmbRelocate = NewCombo();
        _cmbRelocate.Width = UiMetrics.CenterComboWidth;
        _cmbRelocate.Margin = new Padding(0, 4, 8, 0);
        _cmbRelocate.AccessibleName = "Centro de destino de la reubicación";
        foreach (int center in _centers) _cmbRelocate.Items.Add(NodeName(center));
        _cmbRelocate.SelectedIndex = 0;
        _cmbRelocate.SelectedIndexChanged += (_, _) => UpdateFleetActions();
        actions.Controls.Add(_cmbRelocate);

        _btnRelocate = NewButton("Reubicar", ButtonKind.Outline, UiMetrics.RelocateButtonWidth, UiMetrics.ActionButtonHeight);
        _btnRelocate.Margin = Padding.Empty;
        _btnRelocate.Click += (_, _) => RunFleetAction(id =>
        {
            int center = _centers[_cmbRelocate.SelectedIndex];
            _service.RelocateVehicle(id, center);
            return $"{id} se reubicó en {NodeName(center)}.";
        });
        actions.Controls.Add(_btnRelocate);

        _btnRepair = NewButton("Enviar a reparación", ButtonKind.Outline, UiMetrics.RepairButtonWidth, UiMetrics.ActionButtonHeight);
        _btnRepair.Margin = new Padding(0, 8, 0, 0);
        _btnRepair.Click += (_, _) => RunFleetAction(id =>
        {
            bool inRepair = _service.Fleet.FindById(id)!.Status == VehicleStatus.EnReparacion;
            _service.SetVehicleRepair(id, !inRepair);
            return inRepair ? $"{id} quedó reparado y disponible." : $"{id} entró a reparación.";
        });
        actions.Controls.Add(_btnRepair);
        HookDisabledTips(actions);
        _fleetActions = actions;
        t.Controls.Add(actions, 1, 1);

        card.Controls.Add(t);
        return card;
    }

    private string? SelectedFleetId() =>
        _dgvFleet.SelectedRows.Count == 0 ? null : _dgvFleet.SelectedRows[0].Cells[0].Value as string;

    private void RunFleetAction(Func<string, string> action)
    {
        if (SelectedFleetId() is not { } id) return;
        try
        {
            FinishAction(action(id), Tone.Success);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ShowResult(ex.Message, Tone.Warn);
        }
    }

    /// <summary>Reescribe la tabla de flota y el conteo de disponibles por centro, conservando la selección.</summary>
    /// <summary>Agrega al combo de reubicación los centros nuevos y actualiza el conteo por centro.</summary>
    private void RefreshFleetCenters()
    {
        _centers = _service.GetDistributionCenters();
        for (int i = _cmbRelocate.Items.Count; i < _centers.Length; i++)
            _cmbRelocate.Items.Add(NodeName(_centers[i]));
        RefreshFleetPanel();
    }

    private void RefreshFleetPanel()
    {
        Fleet fleet = _service.Fleet;
        while (_dgvFleet.Rows.Count < fleet.Count) _dgvFleet.Rows.Add();
        for (int i = 0; i < fleet.Count; i++)
        {
            Vehicle v = fleet[i];
            _dgvFleet.Rows[i].SetValues(
                v.VehicleId,
                VehicleStatusRules.NameOf(v.Status),
                v.Status == VehicleStatus.EnRuta ? $"Salió de {NodeName(v.CurrentNodeId)}" : NodeName(v.CurrentNodeId),
                $"{v.AssignedOrderCount} de {v.MaxOrderCount} · {v.CurrentWeightKg():0.#} de {v.MaxWeightKg:0} kg");
        }

        string counts = "Flota · disponibles por centro:";
        for (int i = 0; i < _centers.Length; i++)
            counts += $"{(i == 0 ? " " : "  ·  ")}{NodeName(_centers[i])}: {fleet.CountAvailableAt(_centers[i])}";
        _lblFleetCounts.Text = counts;
        UpdateFleetActions();
    }

    private void UpdateFleetActions()
    {
        Vehicle? v = SelectedFleetId() is { } id ? _service.Fleet.FindById(id) : null;
        string? blocked = v is null ? "Seleccione un vehículo en la tabla de flota."
            : v.Status == VehicleStatus.EnRuta ? $"{v.VehicleId} va en ruta; confirme sus entregas primero."
            : v.Status == VehicleStatus.Disponible && v.AssignedOrderCount > 0 ? $"{v.VehicleId} tiene pedidos cargados."
            : null;

        bool inRepair = v?.Status == VehicleStatus.EnReparacion;
        _btnRepair.Text = inRepair ? "Marcar reparado" : "Enviar a reparación";
        SetAvailability(_btnRepair, blocked is null,
            inRepair ? "El vehículo vuelve a estar disponible." : "El vehículo deja de estar disponible.",
            blocked ?? string.Empty);

        int center = _centers[_cmbRelocate.SelectedIndex];
        string? relocate = blocked
            ?? (inRepair ? $"{v!.VehicleId} está en reparación."
                : v!.CurrentNodeId == center ? $"{v.VehicleId} ya está en {NodeName(center)}."
                : !_service.GetReachability(v.CurrentNodeId)[center]
                    ? $"No hay camino desde {NodeName(v.CurrentNodeId)} hasta {NodeName(center)}."
                : null);
        SetAvailability(_btnRelocate, relocate is null, "Mueve el vehículo al centro elegido.", relocate ?? string.Empty);
    }
}
