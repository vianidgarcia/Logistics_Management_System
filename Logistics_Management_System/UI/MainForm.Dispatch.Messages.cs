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

    /// <summary>Explica por qué no se cargó el viaje y qué hacer.</summary>
    private string TripFailureMessage(TripResult result)
    {
        Vehicle v = result.Vehicle;
        return result.Outcome switch
        {
            TripOutcome.VehicleNotAvailable => $"{v.VehicleId} está {VehicleStatusRules.NameOf(v.Status).ToLowerInvariant()}.",
            TripOutcome.VehicleNotAtCenter => $"{v.VehicleId} está en {NodeName(v.CurrentNodeId)}: reubíquelo en un centro.",
            TripOutcome.NoPendingOrders or TripOutcome.NothingSelected => "No hay pedidos pendientes que asignar.",
            TripOutcome.OnlyUnreachableOrders => "El vehículo no sale: los pedidos pendientes no tienen camino desde " +
                                                 $"{NodeName(v.CurrentNodeId)}. Reabra o agregue un tramo en Rutas.",
            TripOutcome.NothingFits => $"El vehículo no sale: los pedidos del camino a {NodeName(result.Destination)} " +
                                       $"no caben en {v.VehicleId} ({v.RemainingWeightKg():0.#} kg y " +
                                       $"{v.MaxOrderCount - v.AssignedOrderCount} pedidos libres).",
            _ => $"El vehículo no sale: ninguno de los pedidos elegidos está en el camino a {NodeName(result.Destination)}, " +
                 "el destino del pedido más urgente."
        };
    }

    /// <summary>Muestra en el combo solo los vehículos disponibles del origen, conservando la selección.</summary>
    private void RefreshVehicleCombo()
    {
        string? selected = _cmbVehicle.SelectedItem as string;
        _refreshingVehicleCombo = true;
        try
        {
            _cmbVehicle.Items.Clear();
            for (int i = 0; i < _service.Fleet.Count; i++)
            {
                Vehicle v = _service.Fleet[i];
                if (v.Status == VehicleStatus.Disponible && v.CurrentNodeId == TripOrigin)
                    _cmbVehicle.Items.Add(v.VehicleId);
            }
            if (_cmbVehicle.Items.Count > 0)
                _cmbVehicle.SelectedIndex = Math.Max(0, selected is null ? 0 : _cmbVehicle.Items.IndexOf(selected));
            SetAvailability(_cmbVehicle, _cmbVehicle.Items.Count > 0, "Vehículos disponibles en este origen.",
                            $"No hay vehículos disponibles en {NodeName(TripOrigin)}.");
        }
        finally { _refreshingVehicleCombo = false; }
    }

    private static string Plural(long n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";
}
