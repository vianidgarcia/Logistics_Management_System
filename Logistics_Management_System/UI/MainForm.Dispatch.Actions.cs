using System.Globalization;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.UI;

// Página 1, acciones (registrar, asignar, dar salida, entregar, cancelar, deshacer, importar/exportar y buscar).
public sealed partial class MainForm
{
    private void BtnRegister_Click(object? sender, EventArgs e)
    {
        // Cada campo inválido se marca en rojo con su aviso debajo; los datos capturados se conservan.
        ClearFieldErrors();
        TextBox? firstInvalid = null;
        void Fail(TextBox box, string message)
        {
            SetFieldError(box, message);
            firstInvalid ??= box;
        }

        string tracking = _txtTracking.Text.Trim().ToUpper();
        if (string.IsNullOrWhiteSpace(_txtCustomerName.Text))
            Fail(_txtCustomerName, "Ingrese el nombre del cliente.");
        if (tracking.Length == 0)
            Fail(_txtTracking, "Ingrese el número de guía.");
        else if (_service.FindPackageByTracking(tracking) is not null)
            Fail(_txtTracking, $"La guía {tracking} ya existe");

        double weight = 0;
        if (string.IsNullOrWhiteSpace(_txtWeight.Text))
            Fail(_txtWeight, "Ingrese el peso en kg.");
        else if (!double.TryParse(_txtWeight.Text.Trim().Replace(',', '.'), NumberStyles.Float,
                                  CultureInfo.InvariantCulture, out weight) || !double.IsFinite(weight))
            Fail(_txtWeight, "El peso debe ser un número (ej. 3.5)");
        else if (weight <= 0)
            Fail(_txtWeight, "El peso debe ser mayor que 0");

        if (firstInvalid is not null)
        {
            firstInvalid.Focus();
            ShowResult("Revise los campos marcados en rojo y vuelva a registrar; los datos capturados se conservaron.",
                       Tone.Warn);
            return;
        }

        ShipmentPriority priority = _cmbPriority.SelectedIndex == 0
            ? ShipmentPriority.Express
            : ShipmentPriority.Standard;

        int origin = _service.GetDistributionCenters()[_cmbOrderOrigin.SelectedIndex];
        try
        {
            LogisticsNode destination = _deliveryPoints[_cmbDeliveryPoint.SelectedIndex];
            var order = _service.RegisterOrder(
                customerName:   _txtCustomerName.Text.Trim(),
                address:        _txtAddress.Text.Trim(),
                destinationNodeId: destination.NodeId,
                trackingNumber: tracking,
                description:    _txtDescription.Text.Trim(),
                weightKg:       weight,
                priority:       priority,
                originNodeId:   origin);

            ClearRegistrationForm();   // el formulario sigue abierto para capturar otro envío
            bool reachable = _service.GetReachability(origin)[destination.NodeId];
            _cmbTripOrigin.SelectedIndex = _cmbOrderOrigin.SelectedIndex;   // para ver el pedido recién creado
            FinishAction(reachable
                    ? $"Envío registrado: pedido #{order.OrderId}, guía {order.Packages[0].TrackingNumber}, " +
                      $"prioridad {Theme.PriorityText(priority).ToLower()}."
                    : $"Registrado. {destination.Name} no tiene camino desde {NodeName(origin)}; el pedido se quedará " +
                      "pendiente hasta que exista una ruta. Reabra un tramo en Rutas para conectarlo.",
                reachable ? Tone.Success : Tone.Warn, order.OrderId);
        }
        catch (InvalidOperationException ex)
        {
            // La guía se comprobó antes; si aun así el servicio la rechaza, se marca en el campo.
            SetFieldError(_txtTracking, ex.Message.Contains("guía", StringComparison.OrdinalIgnoreCase)
                ? $"La guía {tracking} ya existe" : "No se pudo registrar el envío");
            _txtTracking.Focus();
            ShowResult(ex.Message, Tone.Error);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(ex.Message, "Datos inválidos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private int TripOrigin => _service.GetDistributionCenters()[_cmbTripOrigin.SelectedIndex];

    private Vehicle? SelectedVehicle() =>
        _cmbVehicle.SelectedIndex < 0 ? null : _service.Fleet.FindById((string)_cmbVehicle.SelectedItem!);

    private void ChangeTripOrigin()
    {
        if (_dgvOrders is null) return;
        HideResult();
        _dgvOrders.ClearSelection();
        RefreshOrdersGrid();
        UpdateQueueStatus();
    }

    private void BtnAssign_Click(object? sender, EventArgs e)
    {
        if (SelectedVehicle() is not { } vehicle) return;
        int[] selected = SelectedOrderIds();
        TripResult result = _service.LoadTrip(vehicle.VehicleId, selected.Length == 0 ? null : selected);

        if (!result.Success)
        {
            ShowResult(TripFailureMessage(result), Tone.Warn);
            return;
        }

        int[] loaded = Ids(result.Loaded);
        string omitted = string.Empty;
        void Count(int n, string why)
        {
            if (n > 0) omitted += (omitted.Length == 0 ? "" : ", ") + $"{n} {why}";
        }
        Count(result.OffPath, "fuera del camino");
        Count(result.NotFitting, "sin cupo de peso o de pedidos");
        Count(result.Unreachable, "sin camino");
        int notPending = 0;
        foreach (int id in selected)
            if (Array.IndexOf(loaded, id) < 0 && _service.FindOrderById(id) is { Status: not OrderStatus.Pending })
                notPending++;
        Count(notPending, "que no estaban pendientes");

        FinishAction($"{Plural(loaded.Length, "pedido asignado", "pedidos asignados")} a {vehicle.VehicleId}, " +
                     $"viaje hacia {NodeName(result.Destination)}." +
                     (omitted.Length > 0 ? $" Se omitieron: {omitted}." : string.Empty), Tone.Success, loaded);
    }

    private static int[] Ids(Order[] orders)
    {
        int[] ids = new int[orders.Length];
        for (int i = 0; i < ids.Length; i++) ids[i] = orders[i].OrderId;
        return ids;
    }

    private void BtnDepart_Click(object? sender, EventArgs e)
    {
        if (SelectedVehicle() is not { } vehicle) return;
        string vehicleId = vehicle.VehicleId;
        try
        {
            DepartureResult result = _service.DepartVehicle(vehicleId);
            string returned = result.Returned.Length == 0 ? string.Empty
                : $" {result.Returned.Length} pedido(s) quedaron fuera del camino y volvieron a la cola.";
            string sheet = _service.BuildRouteSheet(result.Route);

            FinishAction($"{vehicleId} salió con {result.Route.Orders.Length} pedido(s): " +
                         $"{result.Route.TotalDistanceKm:0.#} km en {result.Route.Stops.Length} parada(s), " +
                         $"unos {_service.EstimateTravelMinutes(result.Route.TotalDistanceKm)} min." + returned,
                         result.Returned.Length > 0 ? Tone.Warn : Tone.Success, Ids(result.Route.Orders));
            MessageBox.Show(sheet, $"Hoja de ruta — {vehicleId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ShowResult(ex.Message, Tone.Warn);
        }
    }

    private void BtnCancelOrder_Click(object? sender, EventArgs e) =>
        ReportBatch(_service.CancelOrders(SelectedOrderIds()), "cancelado", "cancelados",
                    " Puede recuperarlos con “Deshacer”.");

    private void BtnDeliver_Click(object? sender, EventArgs e) =>
        ReportBatch(_service.ConfirmDeliveries(SelectedOrderIds()), "entregado", "entregados", string.Empty);

    private void ReportBatch(BatchResult result, string one, string many, string hint)
    {
        string skipped = result.SkippedCount == 0 ? string.Empty
            : $" Se omitieron {result.SkippedCount} porque no pueden cambiar: {result.SkippedReason}.";
        if (result.Changed.Length == 0)
        {
            ShowResult("Ningún pedido seleccionado pudo cambiar." + skipped, Tone.Warn);
            return;
        }
        FinishAction($"{Plural(result.Changed.Length, "pedido " + one, "pedidos " + many)}.{hint}{skipped}",
                     result.SkippedCount == 0 ? Tone.Success : Tone.Warn, Ids(result.Changed));
    }

    /// <summary>
    /// Cierra una acción sobre la tabla: refresca todo, desplaza hasta el primer pedido afectado, los resalta
    /// unos 2 segundos y, si los filtros activos ocultan alguno, lo dice en el mensaje.
    /// </summary>
    private void FinishAction(string message, Tone tone, params int[] affectedIds)
    {
        _highlightIds = affectedIds;
        _dgvOrders.ClearSelection();
        RefreshOrdersGrid();
        UpdateQueueStatus();

        int hidden = 0, firstRow = -1;
        foreach (int id in affectedIds)
        {
            int rowIndex = FindOrderRow(id);
            if (rowIndex >= 0) { if (firstRow < 0) firstRow = rowIndex; }
            else if (_service.FindOrderById(id) is not null) hidden++;
        }

        if (affectedIds.Length > 0)
        {
            ApplyHighlight();
            _highlightTimer.Stop();
            _highlightTimer.Start();
        }
        if (firstRow >= 0) ScrollToRow(firstRow);

        if (hidden > 0)
            message += hidden == 1 ? " 1 pedido afectado no se ve con los filtros actuales."
                                   : $" {hidden} pedidos afectados no se ven con los filtros actuales.";
        ShowResult(message, tone);
    }

    /// <summary>Habilita Entregar y Cancelar solo si al menos un pedido seleccionado puede cambiar.</summary>
    private void UpdateDeliverButton()
    {
        int[] selected = SelectedOrderIds();
        bool canDeliver = AnyCanBecome(selected, OrderStatus.Delivered);
        bool canCancel = AnyCanBecome(selected, OrderStatus.Cancelled);
        string none = "Seleccione uno o varios pedidos en la tabla.";
        string deliverTip = "Confirma la entrega de los pedidos seleccionados que van en ruta.";
        string deliverWhy = "Confirmar entrega: " + (selected.Length == 0 ? none : "ningún pedido seleccionado va en ruta.");
        string cancelTip = "Cancela los pedidos seleccionados que estén pendientes o asignados; se puede deshacer.";
        string cancelWhy = "Cancelar: " + (selected.Length == 0 ? none : "ningún pedido seleccionado está pendiente o asignado.");

        SetAvailability(_btnDeliver, canDeliver, deliverTip, deliverWhy);
        SetAvailability(_btnCancelOrder, canCancel, cancelTip, cancelWhy);

        // El menú del clic derecho usa exactamente la misma regla
        _miDeliver.Enabled = canDeliver;
        _miDeliver.ToolTipText = canDeliver ? deliverTip : deliverWhy;
        _miCancel.Enabled = canCancel;
        _miCancel.ToolTipText = canCancel ? cancelTip : cancelWhy;
        UpdateTripButtons();
    }

    private bool AnyCanBecome(int[] ids, OrderStatus target)
    {
        foreach (int id in ids)
            if (_service.FindOrderById(id) is { } order && OrderStatusRules.IsValidTransition(order.Status, target))
                return true;
        return false;
    }

    /// <summary>Habilita «Asignar viaje» y «Salida» según el vehículo elegido y la selección.</summary>
    private void UpdateTripButtons()
    {
        if (_btnAssign is null || _btnDepart is null) return;
        Vehicle? vehicle = SelectedVehicle();
        int assigned = vehicle?.CountByStatus(OrderStatus.Assigned) ?? 0;
        _lblVehicleLoad.Text = vehicle is null ? string.Empty
            : assigned == 1 ? "(1 asignado)" : $"({assigned} asignados)";

        string noVehicle = $"No hay vehículos disponibles en {NodeName(TripOrigin)}. Reubique o repare uno en el panel de flota.";
        int[] selected = SelectedOrderIds();
        string? why = vehicle is null ? noVehicle
            : _service.PeekNextPending(TripOrigin) is null ? $"No hay pedidos pendientes en {NodeName(TripOrigin)}."
            : selected.Length > 0 && !AnyCanBecome(selected, OrderStatus.Assigned) ? "Ningún pedido seleccionado está pendiente."
            : null;
        SetAvailability(_btnAssign, why is null,
            "Carga los pedidos pendientes que caen en el camino hacia el más urgente (solo los seleccionados, si hay selección).",
            why ?? string.Empty);
        SetAvailability(_btnDepart, assigned > 0,
            "Salida del vehículo: recorre el camino del viaje y entrega en sus paradas.",
            vehicle is null ? noVehicle : $"{vehicle.VehicleId} no tiene pedidos asignados. Use Asignar viaje primero.");
    }

    private void BtnUndo_Click(object? sender, EventArgs e)
    {
        var record = _service.UndoLastAction();
        if (record is null)
        {
            ShowResult("No hay acciones para deshacer. Registre, asigne o entregue un pedido primero.", Tone.Warn);
            return;
        }

        int[] affected;
        if (record.Orders.Length > 0)
        {
            affected = new int[record.Orders.Length];
            for (int i = 0; i < affected.Length; i++) affected[i] = record.Orders[i].OrderId;
        }
        else
        {
            affected = record.Order is null ? Array.Empty<int>() : new[] { record.Order.OrderId };
        }
        FinishAction(record.DescribeUndo(), Tone.Success, affected);
    }

    private void BtnImport_Click(object? sender, EventArgs e)
    {
        using OpenFileDialog dialog = new()
        {
            Title            = "Importar pedidos",
            Filter           = "Pedidos (*.json)|*.json|Todos los archivos (*.*)|*.*",
            InitialDirectory = Directory.Exists(Path.GetDirectoryName(OrderDataFile.SampleFilePath))
                                   ? Path.GetDirectoryName(OrderDataFile.SampleFilePath)!
                                   : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            FileName         = Path.GetFileName(OrderDataFile.SampleFilePath)
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            OrderDataFile.ImportResult result = OrderDataFile.Import(_service, dialog.FileName);
            if (result.NodesImported > 0) RefreshVertexControls();
            RefreshOrdersGrid();
            UpdateQueueStatus();

            string nodes = result.NodesImported > 0 ? $" y {result.NodesImported} punto(s) nuevo(s) en la red" : string.Empty;
            string[] problems = new string[result.NodeReasons.Length + result.Reasons.Length];
            result.NodeReasons.CopyTo(problems, 0);
            result.Reasons.CopyTo(problems, result.NodeReasons.Length);

            if (problems.Length == 0)
            {
                ShowResult($"Importación completa: {result.Imported} pedidos registrados{nodes}.", Tone.Success);
                return;
            }

            ShowResult($"Importados {result.Imported} pedidos{nodes}; omitidos {problems.Length}. Revise el detalle y corrija el archivo si hace falta.", Tone.Warn);
            int shown = Math.Min(problems.Length, 10);
            string detail = string.Join(Environment.NewLine, problems[..shown]);
            if (problems.Length > shown) detail += $"{Environment.NewLine}… y {problems.Length - shown} más.";
            MessageBox.Show($"Se registraron {result.Imported} pedidos{nodes} y se omitieron {problems.Length}:" +
                            $"{Environment.NewLine}{Environment.NewLine}{detail}",
                            "Resumen de la importación", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "No se pudo importar", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BtnExport_Click(object? sender, EventArgs e)
    {
        if (_service.GetAllOrders().Count == 0)
        {
            ShowResult("No hay pedidos para exportar. Registre o importe pedidos primero.", Tone.Warn);
            return;
        }

        using SaveFileDialog dialog = new()
        {
            Title            = "Exportar pedidos",
            Filter           = "Pedidos (*.json)|*.json",
            FileName         = "pedidos.json",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            int written = OrderDataFile.Export(_service, dialog.FileName);
            ShowResult($"{written} pedidos exportados a {Path.GetFileName(dialog.FileName)}.", Tone.Success);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(ex.Message, "No se pudo exportar", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>
    /// Busca la guía en el AVL y muestra el resultado, con las claves que visitó desde la raíz, en la franja de
    /// mensajes. La comparación con la búsqueda secuencial está en la página Estructuras.
    /// </summary>
    private void BtnSearch_Click(object? sender, EventArgs e)
    {
        string query = _txtSearch.Text.Trim().ToUpper();
        if (query.Length == 0)
        {
            ShowResult("Escriba un número de guía en la caja «Buscar guía…» y presione Buscar.", Tone.Warn);
            _txtSearch.Focus();
            return;
        }

        var (package, visited) = _service.SearchPackageWithTrace(query);
        string path = string.Join(" → ", visited);
        string height = $"altura del AVL: {_service.IndexHeight}";

        if (package is null)
        {
            ShowResult(visited.Length == 0
                ? $"No se encontró la guía {query}: el índice está vacío. Registre un envío primero."
                : $"No se encontró la guía {query} tras {Plural(visited.Length, "comparación", "comparaciones")} " +
                  $"({height}): {path}. Revise el número e intente de nuevo.", Tone.Error);
            return;
        }

        string desc = string.IsNullOrWhiteSpace(package.Description) ? "sin descripción" : package.Description;
        ShowResult($"Encontrado en {Plural(visited.Length, "comparación", "comparaciones")} ({height}): {path}. " +
                   $"Guía {package.TrackingNumber}: {desc}, {package.WeightKg:F2} kg, " +
                   $"{Theme.PriorityText(package.Priority).ToLower()}.", Tone.Success);
    }

    private void ClearRegistrationForm()
    {
        ClearFieldErrors();
        _txtCustomerName.Clear();
        _txtAddress.Clear();
        _cmbDeliveryPoint.SelectedIndex = 0;
        _cmbOrderOrigin.SelectedIndex = _cmbTripOrigin.SelectedIndex;
        _txtTracking.Clear();
        _txtDescription.Clear();
        _txtWeight.Clear();
        _cmbPriority.SelectedIndex = 1;
        _txtCustomerName.Focus();
    }
}
