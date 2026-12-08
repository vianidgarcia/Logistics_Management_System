namespace Logistics_Management_System.Services;

/// <summary>Implementación del buffer de recepción en uso.</summary>
public enum ReceptionBufferKind
{
    /// <summary>Cola circular sobre un arreglo de capacidad fija.</summary>
    Static,

    /// <summary>Cola sobre nodos enlazados, sin tope de capacidad.</summary>
    Dynamic
}

/// <summary>Resultado de cambiar el buffer de recepción con <see cref="LogisticsService.SwitchReceptionBuffer"/>.</summary>
/// <param name="Success">Si el cambio se hizo (o ya estaba en uso esa implementación).</param>
/// <param name="Moved">Pedidos que se migraron al buffer nuevo, en orden FIFO.</param>
/// <param name="Message">Explicación en lenguaje claro del resultado.</param>
public sealed record BufferSwitchResult(bool Success, int Moved, string Message);
