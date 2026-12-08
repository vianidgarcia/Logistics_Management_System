using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Algorithms;

/// <summary>
/// Realiza búsqueda secuencial (lineal) O(n) sobre arreglos de <see cref="Order"/>.
/// Se usa para comparar rendimiento contra la búsqueda O(log n) del ABB.
/// NO usa System.Linq ni colecciones nativas.
/// </summary>
public sealed class LinearPackageSearcher
{
    /// <summary>
    /// Comparaciones de número de guía realizadas por <see cref="FindPackage"/>
    /// desde el último <see cref="ResetComparisons"/>. Crece como O(n) por búsqueda.
    /// </summary>
    public long Comparisons { get; private set; }

    /// <summary>Reinicia el contador de comparaciones. Complejidad: O(1).</summary>
    public void ResetComparisons() => Comparisons = 0;

    /// <summary>
    /// Busca secuencialmente el primer <see cref="Order"/> que contenga un paquete
    /// con el número de guía indicado.
    /// Complejidad: O(n × m) donde n = pedidos y m = paquetes por pedido.
    /// </summary>
    /// <param name="orders">Arreglo de pedidos a explorar.</param>
    /// <param name="orderCount">Número de pedidos válidos en el arreglo.</param>
    /// <param name="trackingNumber">Número de guía a buscar.</param>
    /// <returns>El pedido que contiene el paquete, o <c>null</c> si no se encontró.</returns>
    public Order? FindOrderByTrackingNumber(Order[] orders, int orderCount, string trackingNumber)
    {
        for (int i = 0; i < orderCount; i++)
        {
            Order order = orders[i];
            for (int j = 0; j < order.PackageCount; j++)
            {
                if (order.Packages[j].TrackingNumber == trackingNumber)
                    return order;
            }
        }
        return null;
    }

    /// <summary>
    /// Busca secuencialmente dentro de un arreglo de <see cref="Package"/> por número de guía.
    /// Complejidad: O(n).
    /// </summary>
    /// <param name="packages">Arreglo de paquetes a explorar.</param>
    /// <param name="count">Número de paquetes válidos en el arreglo.</param>
    /// <param name="trackingNumber">Número de guía a buscar.</param>
    /// <returns>El paquete encontrado, o <c>null</c>.</returns>
    public Package? FindPackage(Package[] packages, int count, string trackingNumber)
    {
        for (int i = 0; i < count; i++)
        {
            Comparisons++;
            if (packages[i].TrackingNumber == trackingNumber)
                return packages[i];
        }
        return null;
    }
}