using Logistics_Management_System.Domain.Enums;
namespace Logistics_Management_System.Domain.Entities;

/// <summary>
/// Flota vehicular: colección dinámica de <see cref="Vehicle"/> sobre un arreglo que se duplica
/// al llenarse. El orden de alta define la preferencia de la asignación de carga.
/// </summary>
public sealed class Fleet
{
    private Vehicle[] _vehicles = new Vehicle[4];

    public int Count { get; private set; }

    /// <exception cref="ArgumentOutOfRangeException">Si el índice está fuera de rango.</exception>
    public Vehicle this[int index]
    {
        get
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            return _vehicles[index];
        }
    }

    /// <summary>Agrega un vehículo al final de la flota. O(1) amortizado.</summary>
    public void Add(Vehicle vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);

        if (Count == _vehicles.Length)
        {
            Vehicle[] expanded = new Vehicle[_vehicles.Length * 2];
            for (int i = 0; i < Count; i++)
                expanded[i] = _vehicles[i];
            _vehicles = expanded;
        }
        _vehicles[Count++] = vehicle;
    }

    /// <summary>Busca un vehículo por su identificador. O(v).</summary>
    /// <returns>El vehículo, o <c>null</c> si no existe.</returns>
    public Vehicle? FindById(string vehicleId)
    {
        for (int i = 0; i < Count; i++)
            if (_vehicles[i].VehicleId == vehicleId)
                return _vehicles[i];
        return null;
    }

    /// <summary>Indica si algún vehículo en el depósito tiene todavía cupo de pedidos. O(v).</summary>
    public bool HasFreeSlot()
    {
        for (int i = 0; i < Count; i++)
            if (_vehicles[i].ActiveRoute is null && _vehicles[i].AssignedOrderCount < _vehicles[i].MaxOrderCount)
                return true;
        return false;
    }

    /// <summary>Indica si todos los vehículos tienen una ruta activa (ninguno está en el depósito). O(v).</summary>
    public bool AllOnRoute()
    {
        if (Count == 0) return false;
        for (int i = 0; i < Count; i++)
            if (_vehicles[i].ActiveRoute is null)
                return false;
        return true;
    }

    /// <summary>
    /// Menor número de entregas que faltan para que un vehículo en ruta vuelva al depósito, o 0 si ninguno
    /// está en ruta. O(v).
    /// </summary>
    public int FewestDeliveriesToFreeAVehicle()
    {
        int best = 0;
        for (int i = 0; i < Count; i++)
        {
            if (_vehicles[i].ActiveRoute is null) continue;
            int left = _vehicles[i].CountByStatus(OrderStatus.InTransit);
            if (best == 0 || left < best) best = left;
        }
        return best;
    }

    /// <summary>Total de pedidos cargados entre todos los vehículos.</summary>
    public int TotalAssignedOrders()
    {
        int total = 0;
        for (int i = 0; i < Count; i++)
            total += _vehicles[i].AssignedOrderCount;
        return total;
    }
}
