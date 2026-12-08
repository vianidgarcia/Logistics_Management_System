using Logistics_Management_System.Algorithms;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.Services;

/// <summary>
/// Historial de pedidos y su índice de paquetes. Una sola responsabilidad: guardar los pedidos en orden de
/// número (arreglo con crecimiento por duplicación), buscarlos por número (búsqueda binaria) y por guía
/// (índice AVL, con traza) y contar lo que contiene.
/// </summary>
internal sealed class OrderRegistry
{
    private readonly IPackageIndex _packageIndex;
    private readonly LinearPackageSearcher _sequentialSearcher = new();
    private readonly OrderQuickSorter _orderSorter = new();

    private Order[] _allOrders = new Order[16];
    private int _orderCount;

    public OrderRegistry(IPackageIndex packageIndex)
    {
        ArgumentNullException.ThrowIfNull(packageIndex);
        _packageIndex = packageIndex;
    }

    /// <summary>Total de paquetes indexados.</summary>
    public int IndexedPackageCount => _packageIndex.Count;

    /// <summary>Altura actual del índice (0 si está vacío).</summary>
    public int IndexHeight => _packageIndex.Height;

    /// <summary>Altura mínima posible para los paquetes indexados: ⌈log₂(n + 1)⌉.</summary>
    public int IndexMinimumHeight
    {
        get
        {
            int height = 0;
            for (long capacity = 0; capacity < _packageIndex.Count; capacity = capacity * 2 + 1)
                height++;
            return height;
        }
    }

    /// <summary>Indica si la guía ya está en el índice.</summary>
    public bool ContainsTracking(string trackingNumber) => _packageIndex.Search(trackingNumber) is not null;

    /// <summary>Indexa el paquete y agrega el pedido al historial, duplicando el arreglo si está lleno.</summary>
    public void Add(Order order, Package package)
    {
        _packageIndex.Insert(package);
        Append(order);
    }

    /// <summary>
    /// Quita del índice los paquetes del pedido y, si es el último del historial, lo saca también.
    /// Es la reversión de <see cref="Add"/>.
    /// </summary>
    public void RemoveLast(Order order)
    {
        for (int i = 0; i < order.PackageCount; i++)
            _packageIndex.Delete(order.Packages[i].TrackingNumber);

        if (_orderCount > 0 && ReferenceEquals(_allOrders[_orderCount - 1], order))
            _allOrders[--_orderCount] = default!; // Nulificar referencia huérfana
    }

    /// <summary>
    /// Búsqueda binaria por número de pedido: el arreglo de pedidos se llena en orden creciente
    /// de identificador. Complejidad: O(log n).
    /// </summary>
    public Order? FindOrderById(int orderId)
    {
        int low = 0, high = _orderCount - 1;
        while (low <= high)
        {
            int mid = low + (high - low) / 2;
            int id = _allOrders[mid].OrderId;
            if      (id == orderId) return _allOrders[mid];
            else if (id < orderId)  low  = mid + 1;
            else                    high = mid - 1;
        }
        return null;
    }

    /// <summary>Busca un paquete por número de guía en el AVL (O(log n) en el peor caso).</summary>
    public Package? FindPackageByTracking(string trackingNumber) => _packageIndex.Search(trackingNumber);

    /// <summary>Todos los paquetes ordenados por número de guía (In-Order).</summary>
    public Package[] GetAllPackagesOrdered() => _packageIndex.GetAllInOrder();

    /// <summary>
    /// Busca una guía en el AVL y devuelve el camino de claves visitadas desde la raíz. O(log n).
    /// </summary>
    public (Package? Package, string[] Visited) SearchPackageWithTrace(string trackingNumber)
    {
        Package? found = _packageIndex.SearchWithTrace(trackingNumber, out string[] visited);
        return (found, visited);
    }

    /// <summary>
    /// Busca la guía de forma secuencial, en el orden en que se registraron los pedidos, y cuenta las
    /// comparaciones. Complejidad: O(n).
    /// </summary>
    public (long Comparisons, bool Found) CountSequentialSearchComparisons(string trackingNumber)
    {
        int total = 0;
        for (int i = 0; i < _orderCount; i++) total += _allOrders[i].PackageCount;

        Package[] packages = new Package[total];
        int index = 0;
        for (int i = 0; i < _orderCount; i++)
            for (int j = 0; j < _allOrders[i].PackageCount; j++)
                packages[index++] = _allOrders[i].Packages[j];

        _sequentialSearcher.ResetComparisons();
        Package? found = _sequentialSearcher.FindPackage(packages, total, trackingNumber);
        return (_sequentialSearcher.Comparisons, found is not null);
    }

    /// <summary>Cuántos pedidos registrados están en el estado indicado. Complejidad: O(n).</summary>
    public int CountOrders(OrderStatus status)
    {
        int count = 0;
        for (int i = 0; i < _orderCount; i++)
            if (_allOrders[i].Status == status) count++;
        return count;
    }

    /// <summary>El arreglo de pedidos registrados y su cantidad.</summary>
    public (Order[] Orders, int Count) GetAllOrders() => (_allOrders, _orderCount);

    /// <summary>Pone en 0 el turno de despacho de todos los pedidos registrados. O(n).</summary>
    public void ResetDispatchTurns()
    {
        for (int i = 0; i < _orderCount; i++)
            _allOrders[i].DispatchTurn = 0;
    }

    /// <summary>
    /// Copia del catálogo filtrada por estado y prioridad y ordenada con QuickSort propio.
    /// El arreglo interno de pedidos no se modifica.
    /// </summary>
    public (Order[] Orders, int Count) GetOrdersView(OrderStatus? status, ShipmentPriority? priority,
                                                     OrderSortCriteria criteria, bool descending)
    {
        Order[] view = OrderFilter.Apply(_allOrders, _orderCount, status, priority, out int matched);
        _orderSorter.Sort(view, matched, criteria, descending);
        return (view, matched);
    }

    private void Append(Order order)
    {
        if (_orderCount == _allOrders.Length)
        {
            Order[] expanded = new Order[_allOrders.Length * 2];
            for (int i = 0; i < _orderCount; i++)
                expanded[i] = _allOrders[i];
            _allOrders = expanded;
        }
        _allOrders[_orderCount++] = order;
    }
}
