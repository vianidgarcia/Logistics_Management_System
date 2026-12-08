namespace Logistics_Management_System.Domain.Enums;

/// <summary>
/// Define el nivel de prioridad de un envío dentro del sistema logístico.
/// Los valores numéricos determinan el orden en la cola de prioridad (menor = más urgente).
/// </summary>
public enum ShipmentPriority
{
    /// <summary>Envío urgente con entrega en el día o al día siguiente.</summary>
    Express = 1,

    /// <summary>Envío regular con tiempo de entrega estándar.</summary>
    Standard = 2
}
