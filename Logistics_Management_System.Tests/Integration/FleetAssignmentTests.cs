using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.Integration;

public class FleetAssignmentTests
{
    private static Order Register(LogisticsService service, string tracking,
                                  ShipmentPriority priority = ShipmentPriority.Standard,
                                  double weightKg = 1.0) =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", 3,
                              tracking, "Paquete de prueba", weightKg, priority);

    // ── Flota y asignador ────────────────────────────────────────────────────

    [Fact]
    public void Fleet_CreceMasAllaDeSuCapacidadInicial()
    {
        Fleet fleet = new();
        for (int i = 0; i < 10; i++)
            fleet.Add(new Vehicle($"V{i}", "P", 100, 5));

        Assert.Equal(10, fleet.Count);
        Assert.Equal("V9", fleet[9].VehicleId);
    }

    [Fact]
    public void Fleet_IndiceFueraDeRango_Lanza()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("V0", "P", 100, 5));

        Assert.Throws<ArgumentOutOfRangeException>(() => fleet[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => fleet[-1]);
    }

    [Fact]
    public void Asignador_MejorAjuste_ElijeElVehiculoConMenosHolguraDondeCabe()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("GRANDE", "B", 100, 5));
        fleet.Add(new Vehicle("CHICO", "A", 10, 5));
        FleetLoadAssigner assigner = new();

        Vehicle? ligero = assigner.Assign(fleet, OrderWith(1, Pkg("A", 5)));    // cabe en ambos: gana el más ajustado
        Vehicle? pesado = assigner.Assign(fleet, OrderWith(2, Pkg("B", 50)));   // solo cabe en el grande

        Assert.Equal("CHICO", ligero!.VehicleId);
        Assert.Equal("GRANDE", pesado!.VehicleId);
    }

    [Fact]
    public void Asignador_MejorAjuste_ConsideraLaCargaActualYNoSoloLaCapacidad()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("A", "1", 100, 5));
        fleet.Add(new Vehicle("B", "2", 100, 5));
        FleetLoadAssigner assigner = new();
        assigner.Assign(fleet, OrderWith(1, Pkg("X", 60)));   // empate: el primero (A) queda con 40 kg libres

        Vehicle? next = assigner.Assign(fleet, OrderWith(2, Pkg("Y", 30)));

        Assert.Equal("A", next!.VehicleId);                   // A (40 libres) es más ajustado que B (100 libres)
    }

    [Fact]
    public void Asignador_EmpateDeHolgura_GanaElPrimeroDeLaFlota()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("PRIMERO", "1", 100, 5));
        fleet.Add(new Vehicle("SEGUNDO", "2", 100, 5));

        Assert.Equal("PRIMERO", new FleetLoadAssigner().Assign(fleet, OrderWith(1, Pkg("A", 5)))!.VehicleId);
    }

    [Fact]
    public void Asignador_NingunVehiculoTieneCapacidad_DevuelveNull()
    {
        Fleet fleet = new();
        fleet.Add(new Vehicle("V", "A", 10, 5));

        Assert.Null(new FleetLoadAssigner().Assign(fleet, OrderWith(1, Pkg("A", 11))));
        Assert.Null(new FleetLoadAssigner().Assign(new Fleet(), OrderWith(2, Pkg("B"))));
    }

    // ── Integración con el servicio ──────────────────────────────────────────

    [Fact]
    public void Asignacion_PedidoQueNoCabeEnElMasAjustado_SeCargaEnElSiguienteVehiculo()
    {
        LogisticsService service = new();
        Register(service, "GRANDE-1", weightKg: 480);   // solo cabe en VEH-001 (500 kg)
        Register(service, "GRANDE-2", weightKg: 250);   // ya no cabe en VEH-001; sí en VEH-002

        service.AssignNextOrder();
        service.AssignNextOrder();

        Assert.Equal(1, service.Fleet[0].AssignedOrderCount);
        Assert.Equal(1, service.Fleet[1].AssignedOrderCount);
        Assert.Equal(0, service.Fleet[2].AssignedOrderCount);
    }

    [Fact]
    public void Asignacion_NotaDeAuditoriaIndicaElVehiculo()
    {
        LogisticsService service = new();
        Register(service, "A-1", weightKg: 480);
        Register(service, "A-2", weightKg: 250);
        service.AssignNextOrder();
        service.AssignNextOrder();

        Assert.Contains("VEH-002", service.UndoLastAction()!.Description);
    }

    [Fact]
    public void Undo_AsignacionEnSegundoVehiculo_LoDescargaDeEseVehiculo()
    {
        LogisticsService service = new();
        Register(service, "A-1", weightKg: 480);
        Register(service, "A-2", weightKg: 250);
        service.AssignNextOrder();
        service.AssignNextOrder();

        service.UndoLastAction();

        Assert.Equal(1, service.Fleet[0].AssignedOrderCount);
        Assert.Equal(0, service.Fleet[1].AssignedOrderCount);
    }

    [Fact]
    public void Asignacion_MasPesadoQueCualquierVehiculo_QuedaPendienteYEnLaCola()
    {
        LogisticsService service = new();
        Order heavy = Register(service, "ENORME", weightKg: 501);

        AssignmentResult result = service.AssignNextOrder();

        Assert.Equal(AssignmentOutcome.NothingFits, result.Outcome);
        Assert.Equal(OrderStatus.Pending, heavy.Status);
        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Equal(0, service.Fleet.TotalAssignedOrders());
    }

    [Fact]
    public void Asignacion_VariosPedidosLigeros_LlenanLaFlotaDelMasAjustadoAlMasHolgado()
    {
        LogisticsService service = new();
        for (int i = 0; i < 100; i++)
            Register(service, $"G-{i:D3}");
        for (int i = 0; i < 100; i++)
            service.AssignNextOrder();

        // VEH-003 (150 kg, 15 pedidos) se llena primero, luego VEH-002 y al final VEH-001
        Assert.Equal(50, service.Fleet[0].AssignedOrderCount);
        Assert.Equal(30, service.Fleet[1].AssignedOrderCount);
        Assert.Equal(15, service.Fleet[2].AssignedOrderCount);
        Assert.Equal(95, service.Fleet.TotalAssignedOrders());
        Assert.Equal(5, service.QueuedOrderCount);   // los 5 restantes siguen pendientes
    }

    // ── Buffer de recepción dentro del servicio ──────────────────────────────

    [Fact]
    public void RegisterOrder_EntraPrimeroAlBufferDeRecepcion()
    {
        LogisticsService service = new();
        Register(service, "G-1");
        Register(service, "G-2");

        Assert.Equal(2, service.ReceptionBufferCount);
        Assert.Equal(2, service.QueuedOrderCount);
    }

    [Fact]
    public void FlushReceptionBuffer_PasaLosPedidosAColaDePrioridad()
    {
        LogisticsService service = new();
        Register(service, "G-1");
        Register(service, "G-2");

        Assert.Equal(2, service.FlushReceptionBuffer());

        Assert.Equal(0, service.ReceptionBufferCount);
        Assert.Equal(2, service.QueuedOrderCount);
    }

    [Fact]
    public void Asignacion_ExpressSaleAntesAunqueLleguePorUltimoAlBuffer()
    {
        LogisticsService service = new();
        Register(service, "STD-1");
        Order express = Register(service, "EXP-1", ShipmentPriority.Express);

        Assert.Same(express, service.AssignNextOrder().Order);
    }

    [Fact]
    public void BufferEstaticoLleno_SeVaciaHaciaLaColaYNoPierdePedidos()
    {
        LogisticsService service = new();
        int total = new LogisticsService().DefaultReceptionCapacity * 3 + 5;
        for (int i = 0; i < total; i++)
            Register(service, $"G-{i:D4}");

        Assert.Equal(total, service.QueuedOrderCount);
        Assert.True(service.ReceptionBufferCount <= new LogisticsService().DefaultReceptionCapacity);
        Assert.Equal(total, service.GetAllOrders().Count);
    }

    [Fact]
    public void Undo_RegistroQueSigueEnElBuffer_NoSeDespacha()
    {
        LogisticsService service = new();
        Order kept = Register(service, "KEEP");
        Register(service, "CANCELAR", ShipmentPriority.Express);

        service.UndoLastAction();

        Assert.Equal(1, service.QueuedOrderCount);
        Assert.Same(kept, service.AssignNextOrder().Order);
        Assert.Equal(AssignmentOutcome.NoPendingOrders, service.AssignNextOrder().Outcome);
        Assert.Equal(0, service.QueuedOrderCount);
    }

    [Fact]
    public void ServicioConBufferDinamico_SeComportaIgual()
    {
        LogisticsService service = new(new LinkedQueueBuffer<Order>());
        for (int i = 0; i < 500; i++)
            Register(service, $"G-{i:D4}", i % 2 == 0 ? ShipmentPriority.Express : ShipmentPriority.Standard);

        Assert.Equal(500, service.QueuedOrderCount);
        Assert.Equal(500, service.ReceptionBufferCount);   // nunca se llena
        for (int i = 0; i < 95; i++)   // capacidad de la flota de ejemplo
            Assert.Equal(ShipmentPriority.Express, service.AssignNextOrder().Order!.Priority);
        Assert.Equal(405, service.QueuedOrderCount);
    }

    [Fact]
    public void ServicioConBufferNulo_Lanza()
    {
        Assert.Throws<ArgumentNullException>(() => new LogisticsService(null!));
    }
}
