using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Tests;

internal static class TestData
{
    public static Package Pkg(string trackingNumber,
                              double weightKg = 1.0,
                              string postalCode = "00000",
                              ShipmentPriority priority = ShipmentPriority.Standard) =>
        new(trackingNumber, "Paquete de prueba", weightKg, postalCode, priority);

    public static Customer Client(int id = 1) =>
        new(id, "Cliente Prueba", "Calle 1", "00000", "cliente@prueba.com");

    public static Order OrderWith(int orderId, params Package[] packages)
    {
        Order order = new(orderId, Client(orderId));
        foreach (Package package in packages)
            order.AddPackage(package);
        return order;
    }

    /// <summary>
    /// Misma red de 6 nodos y 8 aristas que usa LogisticsService.
    /// </summary>
    public static WeightedGraph SampleGraph()
    {
        WeightedGraph graph = new(6);

        graph.AddNode(new LogisticsNode(0, "Centro Norte",  LogisticsNodeType.DistributionCenter));
        graph.AddNode(new LogisticsNode(1, "Almacén Este",  LogisticsNodeType.Warehouse));
        graph.AddNode(new LogisticsNode(2, "Centro Sur",    LogisticsNodeType.DistributionCenter));
        graph.AddNode(new LogisticsNode(3, "Punto A",       LogisticsNodeType.DeliveryPoint));
        graph.AddNode(new LogisticsNode(4, "Punto B",       LogisticsNodeType.DeliveryPoint));
        graph.AddNode(new LogisticsNode(5, "Almacén Oeste", LogisticsNodeType.Warehouse));

        graph.AddEdge(0, 1, 10, bidirectional: false);
        graph.AddEdge(0, 2, 20, bidirectional: false);
        graph.AddEdge(1, 3,  5, bidirectional: false);
        graph.AddEdge(1, 4, 15, bidirectional: false);
        graph.AddEdge(2, 4,  8, bidirectional: false);
        graph.AddEdge(2, 5, 12, bidirectional: false);
        graph.AddEdge(3, 5, 25, bidirectional: false);
        graph.AddEdge(4, 5,  6, bidirectional: false);

        return graph;
    }
}
