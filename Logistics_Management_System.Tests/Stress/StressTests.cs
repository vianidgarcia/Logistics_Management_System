using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Algorithms.PackageQuickSorter;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Stress;

/// <summary>
/// Pruebas de estrés con 100,000 elementos. Validan estabilidad y que no haya
/// desbordamientos; no miden tiempos (eso lo hace el banco de pruebas).
/// </summary>
[Trait("Category", "Stress")]
public class StressTests
{
    private const int N = 100_000;

    private static string[] RandomTrackingNumbers(int count, int seed)
    {
        Random random = new(seed);
        string[] keys = new string[count];
        for (int i = 0; i < count; i++)
            keys[i] = $"G{random.Next():X8}-{i:D6}";
        return keys;
    }

    [Fact]
    public void Pila_100k_PushYPop_SinPerdidaDeDatos()
    {
        LinkedAuditStack<int> stack = new();
        for (int i = 0; i < N; i++)
            stack.Push(i);

        for (int i = N - 1; i >= 0; i--)
            Assert.Equal(i, stack.Pop());

        Assert.True(stack.IsEmpty);
    }

    [Fact]
    public void ColaDePrioridad_100k_PrioridadesAleatorias_SalenOrdenadas()
    {
        Random random = new(7);
        MinHeapPriorityQueue<double> queue = new();
        for (int i = 0; i < N; i++)
        {
            double priority = random.NextDouble() * 1_000;
            queue.Enqueue(priority, priority);
        }

        double previous = double.MinValue;
        while (!queue.IsEmpty)
        {
            double current = queue.Dequeue();
            Assert.True(previous <= current);
            previous = current;
        }
    }

    [Fact]
    public void Abb_100k_GuiasAleatorias_InsertaBuscaYElimina()
    {
        string[] keys = RandomTrackingNumbers(N, 11);
        PackageBinarySearchTree tree = new();
        foreach (string key in keys)
            tree.Insert(Pkg(key));

        Assert.Equal(N, tree.Count);
        for (int i = 0; i < N; i += 97)
            Assert.NotNull(tree.Search(keys[i]));

        for (int i = 0; i < N; i += 2)
            Assert.True(tree.Delete(keys[i]));

        Assert.Equal(N / 2, tree.Count);
        Package[] remaining = tree.GetAllInOrder();
        for (int i = 1; i < remaining.Length; i++)
            Assert.True(string.CompareOrdinal(remaining[i - 1].TrackingNumber,
                                              remaining[i].TrackingNumber) < 0);
    }

    [Fact]
    public void QuickSort_100k_PesosAleatorios_QuedaOrdenado()
    {
        Random random = new(3);
        Package[] packages = new Package[N];
        for (int i = 0; i < N; i++)
            packages[i] = Pkg($"G{i}", 0.1 + random.NextDouble() * 100);

        new PackageQuickSorter().Sort(packages, SortCriteria.WeightAscending);

        for (int i = 1; i < N; i++)
            Assert.True(packages[i - 1].WeightKg <= packages[i].WeightKg);
    }

    [Fact]
    public void Servicio_10k_RegistroDespachoYUndo_MantieneConsistencia()
    {
        const int orders = 10_000;
        LogisticsService service = new();
        for (int i = 0; i < orders; i++)
            service.RegisterOrder("Cliente", "Calle", 3, $"GUIA-{i:D5}", "Paquete",
                                  1.0, i % 2 == 0 ? ShipmentPriority.Express : ShipmentPriority.Standard);

        // La flota de ejemplo admite 95 pedidos: se asignan Express hasta llenarla
        const int fleetCapacity = 95;
        for (int i = 0; i < fleetCapacity; i++)
            Assert.Equal(ShipmentPriority.Express, service.AssignNextOrder().Order!.Priority);
        Assert.Equal(AssignmentOutcome.NothingFits, service.AssignNextOrder().Outcome);

        for (int i = 0; i < fleetCapacity; i++)
            service.UndoLastAction();

        Assert.Equal(orders, service.QueuedOrderCount);
        Assert.Equal(orders, service.IndexedPackageCount);
        Assert.Equal(0, service.DefaultVehicle.AssignedOrderCount);
    }
}
