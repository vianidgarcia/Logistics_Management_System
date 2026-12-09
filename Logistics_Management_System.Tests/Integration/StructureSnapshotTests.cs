using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Integration;

public class StructureSnapshotTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard) =>
        service.RegisterOrder("Cliente", "Calle", 3, tracking, "Paquete", 1.0, priority);

    [Fact]
    public void Pila_ToArray_DevuelveLaCimaPrimeroSinModificarla()
    {
        LinkedAuditStack<int> stack = new();
        stack.Push(1); stack.Push(2); stack.Push(3);

        Assert.Equal(new[] { 3, 2, 1 }, stack.ToArray());
        Assert.Equal(3, stack.Count);
        Assert.Equal(3, stack.Peek());
        Assert.Empty(new LinkedAuditStack<int>().ToArray());
    }

    [Fact]
    public void Heap_ToArray_TieneTodosLosElementos()
    {
        MinHeapPriorityQueue<int> heap = new();
        foreach (int n in new[] { 5, 1, 4, 2, 3 })
            heap.Enqueue(n, n);

        int[] copy = heap.ToArray();
        Array.Sort(copy);

        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, copy);
        Assert.Equal(5, heap.Count);
    }

    [Fact]
    public void Buffers_ToArray_DevuelvenOrdenDeLlegada_AunDespuesDeDarLaVuelta()
    {
        CircularArrayBuffer<int> circular = new(3);
        LinkedQueueBuffer<int> linked = new();
        for (int i = 1; i <= 3; i++) { circular.Enqueue(i); linked.Enqueue(i); }
        circular.Dequeue(); circular.Enqueue(4);   // el arreglo dio la vuelta
        linked.Dequeue();   linked.Enqueue(4);

        Assert.Equal(new[] { 2, 3, 4 }, circular.ToArray());
        Assert.Equal(new[] { 2, 3, 4 }, linked.ToArray());
        Assert.Equal(3, circular.Count);
    }

    [Fact]
    public void ServicioReception_SnapshotOmiteCancelados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A");
        Register(service, "B");
        service.UndoLastAction();   // cancela B, que sigue en el buffer

        Order[] snapshot = service.GetReceptionSnapshot();

        Assert.Single(snapshot);
        Assert.Equal("A", snapshot[0].Packages[0].TrackingNumber);
    }

    [Fact]
    public void Servicio_PendientesPorPrioridad_CuentaBufferYColaSinCancelados()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "E1", ShipmentPriority.Express);
        Register(service, "S1");
        service.FlushReceptionBuffer();                    // E1 y S1 pasan al heap
        Register(service, "E2", ShipmentPriority.Express); // queda en el buffer
        Register(service, "S2");
        service.UndoLastAction();                          // cancela S2

        Assert.Equal((2, 1), service.GetPendingByPriority());
    }

    [Fact]
    public void Servicio_AuditSnapshot_CimaPrimero()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "A");
        Register(service, "B");

        AuditRecord[] snapshot = service.GetAuditSnapshot();

        Assert.Equal(2, snapshot.Length);
        Assert.Equal(2, snapshot[0].OrderId);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 3)]
    [InlineData(7, 3)]
    [InlineData(8, 4)]
    public void Servicio_AlturaMinimaDelIndice_EsTechoDeLog2(int packages, int expected)
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 0; i < packages; i++)
            Register(service, $"G-{i:D3}");

        Assert.Equal(expected, service.IndexMinimumHeight);
        Assert.True(service.IndexHeight >= service.IndexMinimumHeight);
    }
}
