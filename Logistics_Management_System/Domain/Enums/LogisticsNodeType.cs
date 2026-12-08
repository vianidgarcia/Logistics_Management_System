namespace Logistics_Management_System.Domain.Enums;

/// <summary>
/// Clasifica el tipo funcional de un nodo dentro de la red logística.
/// </summary>
public enum LogisticsNodeType
{
    /// <summary>Centro de distribución principal o regional.</summary>
    DistributionCenter,

    /// <summary>Punto de entrega final al cliente (domicilio o sucursal).</summary>
    DeliveryPoint,

    /// <summary>Almacén intermedio de tránsito.</summary>
    Warehouse
}
