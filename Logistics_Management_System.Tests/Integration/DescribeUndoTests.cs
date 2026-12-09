using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

/// <summary>Textos en lenguaje claro de Deshacer (pasado) y de su ToolTip (futuro) para cada tipo de acción.</summary>
public class DescribeUndoTests
{
    private const int PuntoA = 3;

    private static Order Register(LogisticsService service, string tracking = "GU-2028") =>
        service.RegisterOrder("Cliente Prueba", "Calle 1", PuntoA, tracking, "Paquete", 1.0, ShipmentPriority.Standard);

    private static AuditRecord Last(LogisticsService service) => service.PeekLastAction()!;

    [Fact]
    public void Registro_ExplicaQueLaGuiaQuedoLibre()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);

        Assert.Equal("Se deshizo el registro del pedido #1. La guía GU-2028 quedó libre.", Last(service).DescribeUndo());
        Assert.Equal("Deshará el registro del pedido #1. La guía GU-2028 quedará libre.", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void Asignacion_ExplicaElEstadoYElTurnoRecuperado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.AssignNextOrder();   // el mejor ajuste para 1 kg es VEH-003

        Assert.Equal("Se deshizo la asignación del pedido #1 a VEH-003. " +
                     "El pedido volvió a Pendiente y recuperó su turno en la cola.", Last(service).DescribeUndo());
        Assert.StartsWith("Deshará la asignación del pedido #1 a VEH-003.", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void Salida_CuentaLosPedidosQueVuelvenAAsignado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        for (int i = 1; i <= 3; i++) { Register(service, $"S-{i}"); service.AssignNextOrder(); }
        service.DepartVehicle("VEH-003");

        Assert.Equal("Se deshizo la salida de VEH-003. Sus 3 pedidos volvieron a Asignado.", Last(service).DescribeUndo());
        Assert.Equal("Deshará la salida de VEH-003. Sus 3 pedidos volverán a Asignado.", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void Salida_ConUnSoloPedido_UsaElSingular()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.AssignNextOrder();
        service.DepartVehicle("VEH-003");

        Assert.Equal("Se deshizo la salida de VEH-003. Su pedido volvió a Asignado.", Last(service).DescribeUndo());
        Assert.Equal("Deshará la salida de VEH-003. Su pedido volverá a Asignado.", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void CancelacionDeUnPendiente_ExplicaQueRecuperaSuTurno()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.CancelOrder(1);

        Assert.Equal("Se deshizo la cancelación del pedido #1. El pedido volvió a Pendiente y recuperó su turno en la cola.",
                     Last(service).DescribeUndo());
        Assert.StartsWith("Deshará la cancelación del pedido #1.", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void CancelacionDeUnAsignado_ExplicaQueSeRecargaEnSuVehiculo()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.AssignNextOrder();
        service.CancelOrder(1);

        Assert.Equal("Se deshizo la cancelación del pedido #1. El pedido volvió a Asignado y se cargó de nuevo en VEH-003.",
                     Last(service).DescribeUndo());
        Assert.Contains("se cargará de nuevo en VEH-003", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void Entrega_DelUltimoPedido_AnuncialaRutaRestaurada()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.AssignNextOrder();
        service.DepartVehicle("VEH-003");
        service.ConfirmDelivery(1);

        Assert.Equal("Se deshizo la entrega del pedido #1. El pedido volvió a En ruta con VEH-003. " +
                     "La ruta de VEH-003 volvió a estar activa.", Last(service).DescribeUndo());
        Assert.Contains("volverá a estar activa", Last(service).DescribePendingUndo());
    }

    [Fact]
    public void Entrega_ConOtrosPedidosEnRuta_NoMencionaLaRuta()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service, "E-1");
        Register(service, "E-2");
        service.AssignNextOrder();
        service.AssignNextOrder();
        service.DepartVehicle("VEH-003");
        service.ConfirmDelivery(1);

        string text = Last(service).DescribeUndo();
        Assert.Equal("Se deshizo la entrega del pedido #1. El pedido volvió a En ruta con VEH-003.", text);
    }

    [Fact]
    public void RegistroInformativo_DiceQueNoHayNadaQueRevertir()
    {
        AuditRecord info = new(7, "Nota");

        Assert.Contains("informativo", info.DescribeUndo());
        Assert.Contains("nada que revertir", info.DescribePendingUndo());
    }

    [Fact]
    public void ElTextoDeDeshacer_NoDependeDelEstadoActualDelPedido()
    {
        LogisticsService service = DispatchHelpers.NewService();
        Register(service);
        service.AssignNextOrder();
        AuditRecord record = service.UndoLastAction()!;   // el pedido ya volvió a Pendiente

        Assert.StartsWith("Se deshizo la asignación del pedido #1 a VEH-003.", record.DescribeUndo());
    }
}
