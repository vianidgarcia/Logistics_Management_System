using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Services;

/// <summary>Situación de un vehículo en este momento, para explicar por qué no se puede asignar.</summary>
/// <param name="VehicleId">Identificador del vehículo.</param>
/// <param name="OnRoute">Si tiene una ruta activa (no está en el depósito).</param>
/// <param name="FreeKg">Peso que todavía le cabe.</param>
/// <param name="FreeSlots">Pedidos más que todavía le caben.</param>
/// <param name="AssignedCount">Pedidos asignados que aún no salen (o en ruta, si va en ruta).</param>
/// <param name="DeliveriesLeft">Entregas que le faltan (pedidos en ruta); 0 si está en el depósito.</param>
public sealed record VehicleSituation(string VehicleId, bool OnRoute, double FreeKg, int FreeSlots,
                                      int AssignedCount, int DeliveriesLeft,
                                      VehicleStatus Status, int NodeId);
