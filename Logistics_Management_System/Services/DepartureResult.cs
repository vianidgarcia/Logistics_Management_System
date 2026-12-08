using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Services;

/// <summary>
/// Resultado de la salida de un vehículo: su hoja de ruta y los pedidos que no pudieron salir
/// (destino sin camino desde la posición del vehículo), que se quedan <c>Assigned</c> a bordo.
/// </summary>
/// <param name="Vehicle">Vehículo que salió.</param>
/// <param name="Route">Hoja de ruta activa; sus pedidos pasaron a <c>InTransit</c>.</param>
/// <param name="Unreachable">Pedidos con destino inalcanzable que siguen asignados al vehículo.</param>
public sealed record DepartureResult(Vehicle Vehicle, DeliveryRoute Route, Order[] Unreachable);
