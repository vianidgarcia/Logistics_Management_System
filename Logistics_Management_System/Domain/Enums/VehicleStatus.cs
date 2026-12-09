namespace Logistics_Management_System.Domain.Enums;

/// <summary>Estado de un vehículo de la flota.</summary>
public enum VehicleStatus
{
    /// <summary>Detenido en un nodo, puede cargar, reubicarse o entrar a reparación.</summary>
    Disponible,

    /// <summary>Salió con pedidos y todavía no entrega el último.</summary>
    EnRuta,

    /// <summary>Fuera de servicio hasta que se marque como reparado.</summary>
    EnReparacion
}
