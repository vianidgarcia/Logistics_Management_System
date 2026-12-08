using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Ordena arreglos de <see cref="Package"/> usando QuickSort in-place.
/// Complejidad promedio: O(n log n). No usa Array.Sort() ni colecciones nativas.
/// </summary>
public sealed class PackageQuickSorter
{
    public enum SortCriteria
    {
        WeightAscending,
        PostalCodeAscending,
        PriorityAscending
    }

    /// <summary>
    /// Comparaciones entre elementos realizadas desde el último <see cref="ResetComparisons"/>.
    /// Sirve para contrastar el costo real con n·log₂n en el banco de pruebas.
    /// </summary>
    public long Comparisons { get; private set; }

    /// <summary>Reinicia el contador de comparaciones. Complejidad: O(1).</summary>
    public void ResetComparisons() => Comparisons = 0;

    /// <summary>
    /// Ordena el arreglo <paramref name="packages"/> in-place con QuickSort
    /// usando el criterio indicado.
    /// </summary>
    /// <param name="packages">Arreglo a ordenar (se modifica directamente).</param>
    /// <param name="criteria">Criterio de ordenamiento.</param>
    public void Sort(Package[] packages, SortCriteria criteria)
    {
        if (packages is null || packages.Length < 2) return;
        QuickSort(packages, 0, packages.Length - 1, criteria);
    }

    /// <summary>
    /// QuickSort in-place con partición de 3 vías (Dutch National Flag) y pivote mediana de tres.
    /// Evita degradación O(n²) ante múltiples elementos duplicados y acota la pila a O(log n).
    /// </summary>
    private void QuickSort(Package[] arr, int low, int high, SortCriteria criteria)
    {
        while (low < high)
        {
            PlaceMedianOfThreePivot(arr, low, high, criteria);
            Package pivot = arr[high];

            // Partición de 3 vías: [low..lt-1] < pivot, [lt..gt] == pivot, [gt+1..high] > pivot
            int lt = low;
            int gt = high;
            int i  = low;

            while (i <= gt)
            {
                int cmp = Compare(arr[i], pivot, criteria);
                if (cmp < 0)
                {
                    Swap(arr, lt, i);
                    lt++;
                    i++;
                }
                else if (cmp > 0)
                {
                    Swap(arr, i, gt);
                    gt--;
                }
                else
                {
                    i++;
                }
            }

            // Recursión sobre el subarreglo más pequeño para acotar la pila a O(log n)
            if (lt - low < high - gt)
            {
                QuickSort(arr, low, lt - 1, criteria);
                low = gt + 1;
            }
            else
            {
                QuickSort(arr, gt + 1, high, criteria);
                high = lt - 1;
            }
        }
    }

    /// <summary>
    /// Compara los elementos izquierdo (<paramref name="low"/>), central y derecho (<paramref name="high"/>),
    /// los ordena entre sí y coloca la mediana en <paramref name="high"/> como pivote antes de particionar.
    /// </summary>
    private void PlaceMedianOfThreePivot(Package[] arr, int low, int high, SortCriteria criteria)
    {
        int mid = low + (high - low) / 2;

        if (Compare(arr[mid], arr[low], criteria) < 0)
            Swap(arr, low, mid);

        if (Compare(arr[high], arr[low], criteria) < 0)
            Swap(arr, low, high);

        if (Compare(arr[high], arr[mid], criteria) < 0)
            Swap(arr, mid, high);

        // En este punto arr[low] <= arr[mid] <= arr[high]; la mediana está en mid.
        // Se mueve a high para que la partición la utilice como pivote.
        Swap(arr, mid, high);
    }

    /// <summary>
    /// Compara dos paquetes según el criterio de ordenamiento seleccionado.
    /// </summary>
    /// <returns>Negativo si a &lt; b, 0 si a == b, positivo si a &gt; b.</returns>
    private int Compare(Package a, Package b, SortCriteria criteria)
    {
        Comparisons++;
        return criteria switch
        {
            SortCriteria.WeightAscending =>
                a.WeightKg.CompareTo(b.WeightKg),

            SortCriteria.PostalCodeAscending =>
                string.Compare(a.DestinationPostalCode, b.DestinationPostalCode,
                               StringComparison.Ordinal),

            SortCriteria.PriorityAscending =>
                ((int)a.Priority).CompareTo((int)b.Priority),

            _ => 0
        };
    }

    /// <summary>
    /// Intercambia dos elementos del arreglo.
    /// </summary>
    private static void Swap(Package[] arr, int i, int j)
    {
        Package temp = arr[i];
        arr[i] = arr[j];
        arr[j] = temp;
    }
}