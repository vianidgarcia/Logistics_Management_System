using System.Globalization;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.UI;

// Página 1, acciones (registrar, asignar, dar salida, entregar, cancelar, deshacer, importar/exportar y buscar).
public sealed partial class MainForm
{
    // ── Acciones ─────────────────────────────────────────────────────────────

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
                priority:       priority);

            ClearRegistrationForm();   // el formulario sigue abierto para capturar otro envío
            bool reachable = _service.IsReachableFromDepot(destination.NodeId);
            FinishAction(reachable
                    ? $"Envío registrado: pedido #{order.OrderId}, guía {order.Packages[0].TrackingNumber}, " +
                      $"prioridad {Theme.PriorityText(priority).ToLower()}."
                    : $"Registrado. {destination.Name} no tiene camino desde el depósito; el pedido se quedará " +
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

    private void BtnAssign_Click(object? sender, EventArgs e)
    {
        AssignmentResult result = _service.AssignNextOrder();

        string extra = string.Empty;
        if (result.UnreachableCount > 0)
            extra += $" Se omitieron {result.UnreachableCount} pedido(s) sin camino desde el depósito; conservan su turno.";
        if (result.Success && result.SkippedCount > 0)
            extra += $" {result.SkippedCount} pedido(s) no cupieron y conservan su turno.";

        switch (result.Outcome)
        {
            case AssignmentOutcome.Assigned:
                FinishAction($"Pedido #{result.Order!.OrderId} de {result.Order.Customer.FullName}, " +
                             $"guía {result.Order.Packages[0].TrackingNumber}, asignado a {result.Vehicle!.VehicleId}." + extra,
                             Tone.Success, result.Order.OrderId);
                break;
            case AssignmentOutcome.AllVehiclesOnRoute:
                FinishAction(AllOnRouteMessage(), Tone.Warn);
                break;
            case AssignmentOutcome.NothingFits:
                FinishAction(NothingFitsMessage() + extra, Tone.Warn);
                PreselectDepartVehicle();
                break;
            case AssignmentOutcome.OnlyUnreachableOrders:
                FinishAction($"Los {result.UnreachableCount} pedido(s) que quedan no tienen camino desde el depósito. " +
                             "Reabra un tramo en Rutas para conectarlos o cancélelos.", Tone.Warn);
                break;
            default:
                FinishAction("No hay pedidos pendientes. Registre un envío con “+ Nuevo envío”.", Tone.Warn);
                break;
        }
    }

    /// <summary>Deja elegido en el combo el vehículo al que conviene darle salida, para que «Salida» quede a un clic.</summary>
    private void PreselectDepartVehicle()
    {
        if (_service.GetVehicleReadyToDepart() is not { } vehicle) return;
        for (int i = 0; i < _service.Fleet.Count; i++)
            if (_service.Fleet[i].VehicleId == vehicle.VehicleId)
            {
                _cmbVehicle.SelectedIndex = i;
                return;
            }
    }

    /// <summary>Reescribe los textos del combo de vehículos conservando la selección.</summary>
    private void RefreshVehicleCombo()
    {
        int selected = _cmbVehicle.SelectedIndex;
        _refreshingVehicleCombo = true;
        try
        {
            for (int i = 0; i < _service.Fleet.Count; i++)
            {
                string text = VehicleItemText(_service.Fleet[i]);
                if ((string?)_cmbVehicle.Items[i] != text) _cmbVehicle.Items[i] = text;
            }
            if (_cmbVehicle.SelectedIndex != selected) _cmbVehicle.SelectedIndex = selected;
        }
        finally { _refreshingVehicleCombo = false; }
    }

    private void BtnDepart_Click(object? sender, EventArgs e)
    {
        string vehicleId = _service.Fleet[_cmbVehicle.SelectedIndex].VehicleId;
        try
        {
            DepartureResult result = _service.DepartVehicle(vehicleId);

            string sheet = _service.BuildRouteSheet(result.Route);
            if (result.Unreachable.Length > 0)
            {
                string ids = "";
                for (int i = 0; i < result.Unreachable.Length; i++)
                    ids += (i == 0 ? "" : ", ") + "#" + result.Unreachable[i].OrderId;
                sheet += $"{Environment.NewLine}{Environment.NewLine}Sin camino (siguen asignados al vehículo): {ids}";
            }

            int[] departed = new int[result.Route.Orders.Length];
            for (int i = 0; i < departed.Length; i++) departed[i] = result.Route.Orders[i].OrderId;

            FinishAction($"{vehicleId} salió con {result.Route.Orders.Length} pedido(s): " +
                         $"{result.Route.TotalDistanceKm:0.#} km en {result.Route.Stops.Length} parada(s), " +
                         $"unos {LogisticsService.EstimateTravelMinutes(result.Route.TotalDistanceKm)} min." +
                         (result.Unreachable.Length > 0
                             ? $" {result.Unreachable.Length} pedido(s) sin camino siguen asignados al vehículo."
                             : string.Empty),
                         result.Unreachable.Length > 0 ? Tone.Warn : Tone.Success, departed);
            MessageBox.Show(sheet, $"Hoja de ruta — {vehicleId}", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ShowResult(ex.Message, Tone.Warn);
        }
    }

    private void BtnCancelOrder_Click(object? sender, EventArgs e)
    {
        if (SelectedOrderId() is not int id)
        {
            ShowResult("Seleccione en la tabla el pedido que desea cancelar y vuelva a presionar “Cancelar pedido”.", Tone.Warn);
            return;
        }

        try
        {
            var order = _service.CancelOrder(id);
            FinishAction($"Pedido #{order.OrderId} cancelado. Puede recuperarlo con “Deshacer”.", Tone.Success, order.OrderId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ShowResult(ex.Message, Tone.Warn);
        }
    }

    private void BtnDeliver_Click(object? sender, EventArgs e)
    {
        if (SelectedOrderId() is not int id)
        {
            ShowResult("Seleccione en la tabla el pedido cuya entrega desea confirmar y vuelva a presionar “Confirmar entrega”.",
                       Tone.Warn);
            return;
        }

        try
        {
            var order = _service.ConfirmDelivery(id);
            AuditRecord? last = _service.PeekLastAction();
            string vehicle = last?.LoadedVehicle?.VehicleId ?? "el vehículo";
            string message = $"Pedido #{order.OrderId} entregado por {vehicle}.";
            message += last?.ClearedRoute is not null
                ? $" {vehicle} completó su ruta y está disponible."
                : " Se liberó su cupo en la flota.";
            FinishAction(message, Tone.Success, order.OrderId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException)
        {
            ShowResult(ex.Message, Tone.Warn);
        }
    }

    /// <summary>
    /// Cierra una acción sobre la tabla: refresca todo, selecciona y desplaza hasta el pedido afectado, lo resalta
    /// unos 2 segundos y, si el filtro activo lo oculta, lo dice en el mensaje.
    /// </summary>
    private void FinishAction(string message, Tone tone, params int[] affectedIds)
    {
        _highlightIds = affectedIds;
        RefreshOrdersGrid();
        UpdateQueueStatus();

        int hidden = 0, firstHidden = 0;
        string hidingFilters = string.Empty;
        int firstRow = -1;
        foreach (int id in affectedIds)
        {
            int rowIndex = FindOrderRow(id);
            if (rowIndex >= 0)
            {
                if (firstRow < 0) firstRow = rowIndex;
            }
            else if (_service.FindOrderById(id) is { } order && HidingFilterText(order) is { } filter)
            {
                // Solo cuenta como oculto si el filtro activo de verdad deja fuera al pedido
                if (hidden++ == 0) firstHidden = id;
                if (!hidingFilters.Contains(filter)) hidingFilters += (hidingFilters.Length == 0 ? "" : " / ") + filter;
            }
        }

        if (affectedIds.Length > 0)
        {
            ApplyHighlight();
            _highlightTimer.Stop();
            _highlightTimer.Start();
        }
        if (firstRow >= 0) SelectRow(firstRow);

        if (hidden > 0)
            message += hidden == 1
                ? $" El pedido #{firstHidden} ya no se ve con el filtro “{hidingFilters}”."
                : $" {hidden} de los pedidos afectados ya no se ven con el filtro “{hidingFilters}”.";
        ShowResult(message, tone);
    }

    private void UpdateDeliverButton()
    {
        var order = SelectedOrderId() is int id ? _service.FindOrderById(id) : null;
        string reasonNone = "Seleccione un pedido en la tabla.";
        string deliverTip = "Confirmar entrega: marca el pedido seleccionado como entregado y libera su cupo en la flota.";
        string deliverWhy = "Confirmar entrega: " + (order is null ? reasonNone : "solo se puede confirmar la entrega de un pedido que va en ruta.");
        string cancelTip = "Cancelar pedido: cancela el pedido seleccionado; se puede deshacer.";
        string cancelWhy = "Cancelar pedido: " + (order is null ? reasonNone : "solo se puede cancelar un pedido pendiente o asignado.");

        bool canDeliver = CanDeliver(order), canCancel = CanCancel(order);
        SetAvailability(_btnDeliver, canDeliver, deliverTip, deliverWhy);
        SetAvailability(_btnCancelOrder, canCancel, cancelTip, cancelWhy);

        // El menú del clic derecho usa exactamente la misma regla
        _miDeliver.Enabled = canDeliver;
        _miDeliver.ToolTipText = canDeliver ? deliverTip : deliverWhy;
        _miCancel.Enabled = canCancel;
        _miCancel.ToolTipText = canCancel ? cancelTip : cancelWhy;
    }

    /// <summary>Solo se confirma la entrega de un pedido que va en ruta.</summary>
    private static bool CanDeliver(Order? order) => order?.Status == OrderStatus.InTransit;

    /// <summary>Solo se cancela un pedido pendiente o asignado.</summary>
    private static bool CanCancel(Order? order) => order?.Status is OrderStatus.Pending or OrderStatus.Assigned;

    /// <summary>
    /// Habilita «Salida» solo si el vehículo elegido tiene pedidos asignados, y muestra cuántos tiene.
    /// </summary>
    private void UpdateDepartButton()
    {
        if (_cmbVehicle.SelectedIndex < 0) return;
        Vehicle vehicle = _service.Fleet[_cmbVehicle.SelectedIndex];
        int assigned = vehicle.CountByStatus(OrderStatus.Assigned);
        _lblVehicleLoad.Text = vehicle.ActiveRoute is not null
            ? $"(faltan {vehicle.CountByStatus(OrderStatus.InTransit)})"
            : assigned == 1 ? "(1 asignado)" : $"({assigned} asignados)";
        SetAvailability(_btnDepart, assigned > 0,
            "Salida del vehículo: lo saca a ruta con sus pedidos asignados y calcula la hoja de ruta con Dijkstra.",
            $"Salida del vehículo: {vehicle.VehicleId} no tiene pedidos asignados. Use Asignar siguiente primero.");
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
            RefreshOrdersGrid();
            UpdateQueueStatus();

            if (result.Skipped == 0)
            {
                ShowResult($"Importación completa: {result.Imported} pedidos registrados.", Tone.Success);
                return;
            }

            ShowResult($"Importados {result.Imported}; omitidos {result.Skipped}. Revise el detalle y corrija el archivo si hace falta.", Tone.Warn);
            int shown = Math.Min(result.Skipped, 10);
            string detail = string.Join(Environment.NewLine, result.Reasons[..shown]);
            if (result.Skipped > shown) detail += $"{Environment.NewLine}… y {result.Skipped - shown} más.";
            MessageBox.Show($"Se registraron {result.Imported} pedidos y se omitieron {result.Skipped}:" +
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
        _txtTracking.Clear();
        _txtDescription.Clear();
        _txtWeight.Clear();
        _cmbPriority.SelectedIndex = 1;
        _txtCustomerName.Focus();
    }
}
