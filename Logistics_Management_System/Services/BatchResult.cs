using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Services;

/// <summary>Resultado de aplicar una acción a varios pedidos.</summary>
/// <param name="Changed">Pedidos que cambiaron de estado.</param>
/// <param name="SkippedCount">Pedidos omitidos.</param>
/// <param name="SkippedReason">Por qué se omitieron, agrupado por estado; vacío si no se omitió ninguno.</param>
public sealed record BatchResult(Order[] Changed, int SkippedCount, string SkippedReason);
