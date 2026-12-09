using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Regla única de transiciones de un vehículo: <c>Disponible ⇄ EnRuta</c> y <c>Disponible ⇄ EnReparacion</c>.
/// Un vehículo en ruta no puede pasar a reparación.
/// </summary>
public static class VehicleStatusRules
{
    /// <summary>Indica si el vehículo puede pasar del estado <paramref name="from"/> a <paramref name="to"/>. O(1).</summary>
    public static bool IsValidTransition(VehicleStatus from, VehicleStatus to) => (from, to) switch
    {
        (VehicleStatus.Disponible,   VehicleStatus.EnRuta)       => true,
        (VehicleStatus.EnRuta,       VehicleStatus.Disponible)   => true,
        (VehicleStatus.Disponible,   VehicleStatus.EnReparacion) => true,
        (VehicleStatus.EnReparacion, VehicleStatus.Disponible)   => true,
        _                                                        => false
    };

    /// <summary>Nombre del estado en español, tal como se muestra al usuario.</summary>
    public static string NameOf(VehicleStatus status) => status switch
    {
        VehicleStatus.Disponible   => "Disponible",
        VehicleStatus.EnRuta       => "En ruta",
        VehicleStatus.EnReparacion => "En reparación",
        _                          => status.ToString()
    };
}
