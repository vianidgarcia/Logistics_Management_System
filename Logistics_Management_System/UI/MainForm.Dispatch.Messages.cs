using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.UI;

// Página 1, mensajes y textos que se muestran al usuario.
public sealed partial class MainForm
{
    /// <summary>
    /// Muestra el resultado de una acción en la franja de mensajes de Despacho (una línea; el ToolTip tiene el
    /// texto completo) y lo repite en la barra de estado.
    /// </summary>
    private void ShowResult(string message, Tone tone)
    {
        (Color back, Color fore) = tone switch
        {
            Tone.Success => Theme.Chip("Entregado"),
            Tone.Warn    => Theme.Chip("Asignado"),
            Tone.Error   => Theme.Chip("Cancelado"),
            _            => Theme.Chip("En ruta")
        };
        _resultStrip.BackColor = back;
        foreach (Control c in _resultStrip.Controls) if (c is Button b) { b.BackColor = back; b.ForeColor = fore; }
        _resultIcon.ForeColor = fore;
        _resultText.ForeColor = fore;
        _resultIcon.Text = tone switch { Tone.Success => "✔", Tone.Warn => "⚠", Tone.Error => "✖", _ => "ℹ" };
        _resultText.Text = message;
        _tips.SetToolTip(_resultText, message);
        _resultStrip.Visible = true;
        ShowStatus(message, tone);
    }

    /// <summary>Oculta la franja de mensajes (con la «x» o al empezar otra acción).</summary>
    private void HideResult()
    {
        if (_resultStrip is not null) _resultStrip.Visible = false;
    }

    /// <summary>Une nombres en español: «A», «A y B», «A, B y C».</summary>
    private static string JoinNames(string[] names, int count)
    {
        string text = string.Empty;
        for (int i = 0; i < count; i++)
            text += (i == 0 ? "" : i == count - 1 ? " y " : ", ") + names[i];
        return text;
    }

    /// <summary>
    /// Explica la situación concreta de cada vehículo y qué hacer: «Ningún pedido pendiente cabe ahora. VEH-003 está
    /// en el depósito con 5.1 kg libres (el pedido más ligero pendiente pesa 12 kg). VEH-001 y VEH-002 están en ruta
    /// (faltan 2 y 9 entregas). Opciones: dé salida a VEH-003, o confirme entregas para que regrese un vehículo.»
    /// </summary>
    private string NothingFitsMessage()
    {
        VehicleSituation[] fleet = _service.GetFleetSituation();
        string text = "Ningún pedido pendiente cabe ahora.";

        // En el depósito: cuánto les cabe, y el pedido más ligero con el que se compara
        string[] depotIds = new string[fleet.Length];
        int depotCount = 0;
        string lightest = _service.GetLightestPendingWeightKg() is { } w
            ? $" (el pedido más ligero pendiente pesa {w:0.##} kg)" : string.Empty;
        foreach (VehicleSituation v in fleet)
        {
            if (v.OnRoute) continue;
            depotIds[depotCount++] = v.VehicleId;
            string room = v.FreeSlots <= 0 ? "con el cupo de pedidos lleno" : $"con {v.FreeKg:0.#} kg libres";
            text += $" {v.VehicleId} está en el depósito {room}{(depotCount == 1 ? lightest : string.Empty)}.";
        }

        // En ruta: cuántas entregas les faltan
        string[] routeIds = new string[fleet.Length];
        string[] left = new string[fleet.Length];
        int routeCount = 0;
        foreach (VehicleSituation v in fleet)
        {
            if (!v.OnRoute) continue;
            routeIds[routeCount] = v.VehicleId;
            left[routeCount++] = v.DeliveriesLeft.ToString();
        }
        if (routeCount > 0)
            text += $" {JoinNames(routeIds, routeCount)} {(routeCount == 1 ? "está" : "están")} en ruta " +
                    $"(falta{(routeCount == 1 && left[0] == "1" ? " 1 entrega" : routeCount == 1 ? $"n {left[0]} entregas" : $"n {JoinNames(left, routeCount)} entregas")}).";

        // Acciones posibles
        string[] options = new string[2];
        int optionCount = 0;
        if (_service.GetVehicleReadyToDepart() is { } ready)
            options[optionCount++] = $"dé salida a {ready.VehicleId}";
        if (routeCount > 0)
            options[optionCount++] = "confirme entregas para que regrese un vehículo";
        text += optionCount == 0
            ? " Opciones: cancele el pedido o revise su peso, ningún vehículo puede llevarlo."
            : " Opciones: " + (optionCount == 1 ? options[0] : $"{options[0]}, o {options[1]}") + ".";
        return text;
    }

    /// <summary>«Los 3 vehículos están en ruta. Un vehículo vuelve a estar disponible cuando…».</summary>
    private string AllOnRouteMessage()
    {
        string detail = string.Empty;
        for (int i = 0; i < _service.Fleet.Count; i++)
        {
            Vehicle v = _service.Fleet[i];
            detail += (i == 0 ? "" : " · ") + $"{v.VehicleId}: {v.CountByStatus(OrderStatus.InTransit)} por entregar";
        }
        return $"Los {_service.Fleet.Count} vehículos están en ruta. Un vehículo vuelve a estar disponible cuando se " +
               $"confirma la entrega de todos sus pedidos ({detail}).";
    }

    /// <summary>Texto del vehículo en el combo: «VEH-001» o «VEH-001 · faltan 2 entregas» si va en ruta.</summary>
    private static string VehicleItemText(Vehicle v) =>
        v.ActiveRoute is null ? v.VehicleId
            : $"{v.VehicleId} · faltan {Plural(v.CountByStatus(OrderStatus.InTransit), "entrega", "entregas")}";

    /// <summary>
    /// Nombre de los filtros activos que dejan fuera al pedido («Pendiente», «Express» o «Pendiente + Express»),
    /// o <c>null</c> si ningún filtro lo oculta.
    /// </summary>
    private string? HidingFilterText(Order order)
    {
        string status = _statusFilter is { } s && order.Status != s ? Theme.StatusText(s) : string.Empty;
        string priority = _priorityFilter is { } p && order.Priority != p ? Theme.PriorityText(p) : string.Empty;
        if (status.Length > 0 && priority.Length > 0) return $"{status} + {priority}";
        string text = status + priority;
        return text.Length == 0 ? null : text;
    }

    private static string Plural(long n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";
}
