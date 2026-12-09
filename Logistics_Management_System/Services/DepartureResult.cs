using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Services;

/// <summary>Resultado de la salida de un vehículo.</summary>
/// <param name="Vehicle">Vehículo que salió.</param>
/// <param name="Route">Hoja de ruta activa; sus pedidos pasaron a <c>InTransit</c>.</param>
/// <param name="Returned">Pedidos cargados que quedaron fuera del camino (la red cambió) y volvieron a la cola.</param>
public sealed record DepartureResult(Vehicle Vehicle, DeliveryRoute Route, Order[] Returned);
