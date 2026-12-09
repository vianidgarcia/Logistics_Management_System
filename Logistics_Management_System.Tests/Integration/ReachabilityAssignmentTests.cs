using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>La asignación salta los pedidos cuyo destino no tiene camino desde el depósito, sin quitarles el turno.</summary>
public class ReachabilityAssignmentTests
{
    private const int PuntoA = 3, PuntoB = 4, PuntoH = 10;

    private static Order Register(LogisticsService service, string tracking, int destination,
                                  ShipmentPriority priority = ShipmentPriority.Standard) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", destination, tracking, "Paquete de prueba", 1.0, priority);

    /// <summary>Aísla el Punto A cerrando sus dos tramos (Almacén Este y Punto B).</summary>
    private static void IsolatePuntoA(LogisticsService service)
    {
        service.CloseRoad(1, PuntoA);
        service.CloseRoad(PuntoA, PuntoB);
    }

    [Fact]
    public void IsReachableFromDepot_PuntoHEstaAislado_YLosDemasPuntosTienenCamino()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Assert.False(service.IsReachableFromDepot(PuntoH));
        Assert.True(service.IsReachableFromDepot(PuntoA));
        Assert.False(service.IsReachableFromDepot(-1));
        Assert.False(service.IsReachableFromDepot(99));
    }

    [Fact]
    public void GetReachabilityFromDepot_UnaEntradaPorNodo_SeActualizaAlCerrarUnTramo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        bool[] before = service.GetReachabilityFromDepot();
        Assert.Equal(11, before.Length);
        Assert.True(before[PuntoA]);

        IsolatePuntoA(service);

        Assert.False(service.GetReachabilityFromDepot()[PuntoA]);
    }

    [Fact]
    public void PedidoADestinoAislado_NoSeAsigna_ConservaSuTurnoYSeCuentaAparte()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order stranded = Register(service, "G-1", PuntoH);
        Order normal = Register(service, "A-1", PuntoA);

        AssignmentResult result = service.AssignNextOrder();

        Assert.True(result.Success);
        Assert.Same(normal, result.Order);                    // saltó al aislado, que iba primero
        Assert.Equal(1, result.UnreachableCount);
        Assert.Equal(0, result.SkippedCount);                 // no es un caso de «no cupo»
        Assert.Equal(OrderStatus.Pending, stranded.Status);
        Assert.Null(stranded.AssignedVehicle);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Same(stranded, service.PeekNextPending());
        service.GetOrdersView(null, null, Logistics_Management_System.Algorithms.OrderSortCriteria.OrderId, false);
        Assert.Equal(1, stranded.DispatchTurn);               // conserva su turno
    }

    [Fact]
    public void SoloPedidosSinCamino_ElResultadoLoDice_YNoSeAuditaNada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "G-1", PuntoH);
        Register(service, "G-2", PuntoH);
        int audit = service.AuditStackDepth;

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.OnlyUnreachableOrders, result.Outcome);
        Assert.False(result.Success);
        Assert.Equal(2, result.UnreachableCount);
        Assert.Equal(2, service.QueuedOrderCount);
        Assert.Equal(audit, service.AuditStackDepth);
    }

    [Fact]
    public void AlReabrirElTramoQueLoConecta_ElPedidoSeAsignaAntesQueLosPosteriores()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Order toA = Register(service, "A-1", PuntoA);
        Order toB = Register(service, "B-1", PuntoB);
        IsolatePuntoA(service);

        AssignmentResult first = service.AssignNextOrder();
        Assert.Same(toB, first.Order);                        // A no tiene camino: se asigna B
        Assert.Equal(1, first.UnreachableCount);
        Assert.Equal(OrderStatus.Pending, toA.Status);

        Order later = Register(service, "B-2", PuntoB);       // llega después de A
        service.ReopenRoad(1, PuntoA);

        AssignmentResult second = service.AssignNextOrder();
        Assert.Same(toA, second.Order);                       // recupera su turno: sale antes que el posterior
        Assert.Equal(0, second.UnreachableCount);
        Assert.Same(later, service.AssignNextOrder().Order);
    }

    [Fact]
    public void SinCupoYSinCamino_NothingFitsConservaLosDosContadores()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "G-1", PuntoH);
        Order heavy = service.RegisterOrder("Cliente", "Calle", PuntoA, "PESADO", "x", 600, ShipmentPriority.Standard);

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.Equal(1, result.SkippedCount);
        Assert.Equal(1, result.UnreachableCount);
        Assert.Equal(OrderStatus.Pending, heavy.Status);
        Assert.Equal(2, service.QueuedOrderCount);
    }

    [Fact]
    public void RegistrarAUnDestinoSinCamino_SePermite()
    {
        LogisticsService service = DispatchHelpers.NewService();

        Order order = Register(service, "G-1", PuntoH);

        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(1, service.QueuedOrderCount);
    }
}
