using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Algorithms;

/// <summary>Criterios con los que se puede ordenar el catálogo de pedidos.</summary>
public enum OrderSortCriteria
{
    OrderId,
    CustomerName,
    TotalWeight,
    Priority,
    Status,
    CreatedAt,

    /// <summary>Turno en la cola de salida; los pedidos fuera de la cola (turno 0) van al final al ordenar ascendente.</summary>
    DispatchTurn
}

/// <summary>
/// Ordena arreglos de <see cref="Order"/> con QuickSort in-place (partición de 3 vías y
/// pivote mediana de tres). Complejidad promedio O(n log n). No usa Array.Sort() ni LINQ.
/// Los empates se resuelven por número de pedido para que el resultado sea determinista.
/// </summary>
public sealed class OrderQuickSorter
{
    /// <summary>Ordena las primeras <paramref name="count"/> posiciones de <paramref name="orders"/>.</summary>
    public void Sort(Order[] orders, int count, OrderSortCriteria criteria, bool descending)
    {
        if (orders is null) throw new ArgumentNullException(nameof(orders));
        if (count < 0 || count > orders.Length) throw new ArgumentOutOfRangeException(nameof(count));
        if (count < 2) return;

        QuickSort(orders, 0, count - 1, criteria, descending);
    }

    private void QuickSort(Order[] arr, int low, int high, OrderSortCriteria criteria, bool desc)
    {
        while (low < high)
        {
            PlaceMedianOfThreePivot(arr, low, high, criteria, desc);
            Order pivot = arr[high];

            // Partición de 3 vías: [low..lt-1] < pivote, [lt..gt] == pivote, [gt+1..high] > pivote
            int lt = low, gt = high, i = low;
            while (i <= gt)
            {
                int cmp = Compare(arr[i], pivot, criteria, desc);
                if (cmp < 0)      { Swap(arr, lt, i); lt++; i++; }
                else if (cmp > 0) { Swap(arr, i, gt); gt--; }
                else              { i++; }
            }

            // Se recursa sobre el lado menor para acotar la pila a O(log n).
            if (lt - low < high - gt)
            {
                QuickSort(arr, low, lt - 1, criteria, desc);
                low = gt + 1;
            }
            else
            {
                QuickSort(arr, gt + 1, high, criteria, desc);
                high = lt - 1;
            }
        }
    }

    private void PlaceMedianOfThreePivot(Order[] arr, int low, int high, OrderSortCriteria criteria, bool desc)
    {
        int mid = low + (high - low) / 2;

        if (Compare(arr[mid],  arr[low], criteria, desc) < 0) Swap(arr, low, mid);
        if (Compare(arr[high], arr[low], criteria, desc) < 0) Swap(arr, low, high);
        if (Compare(arr[high], arr[mid], criteria, desc) < 0) Swap(arr, mid, high);

        Swap(arr, mid, high); // la mediana queda en high y sirve de pivote
    }

    private static int Compare(Order a, Order b, OrderSortCriteria criteria, bool descending)
    {
        int result = criteria switch
        {
            OrderSortCriteria.OrderId      => a.OrderId.CompareTo(b.OrderId),
            OrderSortCriteria.CustomerName => string.Compare(a.Customer.FullName, b.Customer.FullName,
                                                             StringComparison.CurrentCultureIgnoreCase),
            OrderSortCriteria.TotalWeight  => a.TotalWeightKg().CompareTo(b.TotalWeightKg()),
            OrderSortCriteria.Priority     => ((int)a.Priority).CompareTo((int)b.Priority),
            OrderSortCriteria.Status       => ((int)a.Status).CompareTo((int)b.Status),
            OrderSortCriteria.CreatedAt    => a.CreatedAt.CompareTo(b.CreatedAt),
            OrderSortCriteria.DispatchTurn => TurnKey(a).CompareTo(TurnKey(b)),
            _                             => 0
        };

        if (descending) result = -result;
        // Desempate estable por número de pedido, siempre ascendente.
        return result != 0 ? result : a.OrderId.CompareTo(b.OrderId);
    }

    /// <summary>Clave del turno: los pedidos sin turno (0) se consideran después de todos los de la cola.</summary>
    private static int TurnKey(Order order) => order.DispatchTurn == 0 ? int.MaxValue : order.DispatchTurn;

    private static void Swap(Order[] arr, int i, int j)
    {
        Order temp = arr[i];
        arr[i] = arr[j];
        arr[j] = temp;
    }
}
