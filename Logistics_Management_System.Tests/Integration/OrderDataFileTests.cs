using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Integration;

public sealed class OrderDataFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "lms-tests-" + Guid.NewGuid().ToString("N"));

    public OrderDataFileTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string json)
    {
        string path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, json);
        return path;
    }

    [Fact]
    public void ArchivoDeEjemplo_ImportaTreintaRenglones_48ValidosY2Omitidos()
    {
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        Assert.Equal(48, result.Imported);
        Assert.Equal(2, result.Skipped);
        Assert.Equal(48, service.QueuedOrderCount);
        Assert.Equal(48, service.IndexedPackageCount);
        Assert.Contains(result.Reasons, r => r.Contains("ya está registrada"));
        Assert.Contains(result.Reasons, r => r.Contains("peso"));
    }

    [Fact]
    public void ArchivoDeEjemplo_TraePedidosDeLosDosCentros()
    {
        LogisticsService service = new();
        OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        Assert.NotEmpty(service.GetDispatchOrder(0));
        Assert.NotEmpty(service.GetDispatchOrder(2));
    }

    [Fact]
    public void ArchivoDeEjemplo_LasGuiasConsecutivasQuedanEnUnAvlBalanceado()
    {
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        Assert.True(service.IndexHeight <= 7);   // con 48 guías, el mínimo es 6; un ABB sin balanceo daría ~20
        Assert.NotNull(service.FindPackageByTracking("GU-2010"));
    }

    [Fact]
    public void ArchivoDeEjemplo_AlAsignarTodo_UsaVariosVehiculos()
    {
        LogisticsService service = DispatchHelpers.NewService();
        OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        for (int i = 0; i < 48; i++)
            service.AssignNextOrder();

        // Con mejor ajuste los vehículos pequeños también se aprovechan
        Assert.True(service.Fleet[0].AssignedOrderCount + service.Fleet[1].AssignedOrderCount > 0);
        Assert.True(service.Fleet[2].AssignedOrderCount > 0);
    }

    [Fact]
    public void Import_RenglonInvalido_NoDetieneLosDemas()
    {
        string path = Write("""
            [
              {"destinationNode":3,"customer":"Ana","trackingNumber":"A-1","weightKg":2,"priority":"Express"},
              {"destinationNode":3,"customer":"","trackingNumber":"A-2","weightKg":2,"priority":"Express"},
              {"destinationNode":3,"customer":"Luis","trackingNumber":"","weightKg":2,"priority":"Standard"},
              {"destinationNode":3,"customer":"Eva","trackingNumber":"A-4","weightKg":-3,"priority":"Standard"},
              {"destinationNode":3,"customer":"Raúl","trackingNumber":"A-5","weightKg":1,"priority":"Urgente"},
              {"destinationNode":3,"customer":"Sol","trackingNumber":"A-6","weightKg":4,"priority":"standard"}
            ]
            """);
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, path);

        Assert.Equal(2, result.Imported);
        Assert.Equal(4, result.Skipped);
        Assert.Contains("Renglón 2", result.Reasons[0]);
        Assert.NotNull(service.FindPackageByTracking("A-6"));
    }

    [Fact]
    public void Import_DestinoInexistenteONoEsPuntoDeEntrega_SeOmiteConSuMotivo()
    {
        string path = Write("""
            [
              {"destinationNode":3,"customer":"Ana","trackingNumber":"D-1","weightKg":2,"priority":"Express"},
              {"destinationNode":99,"customer":"Luis","trackingNumber":"D-2","weightKg":2,"priority":"Express"},
              {"destinationNode":1,"customer":"Eva","trackingNumber":"D-3","weightKg":2,"priority":"Express"},
              {"customer":"Raúl","trackingNumber":"D-4","weightKg":2,"priority":"Express"}
            ]
            """);
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, path);

        Assert.Equal(1, result.Imported);
        Assert.Equal(3, result.Skipped);
        Assert.Contains("Renglón 2", result.Reasons[0]);
        Assert.Contains("no existe", result.Reasons[0]);
        Assert.Contains("no es un punto de entrega", result.Reasons[1]);
        Assert.Contains("falta el nodo de destino", result.Reasons[2]);
        Assert.Null(service.FindPackageByTracking("D-2"));
    }

    [Fact]
    public void Import_ElDestinoDelArchivoDefineElCodigoPostalDelPedido()
    {
        string path = Write("""[{"destinationNode":6,"customer":"Ana","trackingNumber":"CP-1","weightKg":2,"priority":"Standard"}]""");
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.Import(service, path);

        Order order = service.GetAllOrders().Orders[0];
        Assert.Equal(6, order.DestinationNodeId);
        Assert.Equal("25720", order.Packages[0].DestinationPostalCode);
        Assert.Equal("25720", order.Customer.PostalCode);
    }

    [Fact]
    public void ArchivoDeEjemplo_NingunPedidoVaAlNodoInalcanzable()
    {
        LogisticsService service = DispatchHelpers.NewService();
        OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        var (orders, count) = service.GetAllOrders();
        for (int i = 0; i < count; i++)
            Assert.NotEqual(10, orders[i].DestinationNodeId);
    }

    [Fact]
    public void Import_GuiaRepetidaDentroDelArchivo_SeOmiteLaSegunda()
    {
        string path = Write("""
            [
              {"destinationNode":3,"customer":"Ana","trackingNumber":"x-1","weightKg":2,"priority":"Express"},
              {"destinationNode":3,"customer":"Luis","trackingNumber":"X-1","weightKg":3,"priority":"Standard"}
            ]
            """);
        LogisticsService service = DispatchHelpers.NewService();

        OrderDataFile.ImportResult result = OrderDataFile.Import(service, path);

        Assert.Equal(1, result.Imported);
        Assert.Equal(1, result.Skipped);
    }

    [Fact]
    public void Import_ArchivoInexistente_LanzaFileNotFound()
    {
        Assert.Throws<FileNotFoundException>(() =>
            OrderDataFile.Import(DispatchHelpers.NewService(), Path.Combine(_folder, "no-existe.json")));
    }

    [Theory]
    [InlineData("esto no es json")]
    [InlineData("{\"customer\":\"Ana\"}")]   // objeto suelto, no arreglo
    public void Import_ContenidoInvalido_LanzaInvalidData(string content)
    {
        Assert.Throws<InvalidDataException>(() => OrderDataFile.Import(DispatchHelpers.NewService(), Write(content)));
    }

    [Fact]
    public void Import_ArregloVacio_NoImportaNada()
    {
        OrderDataFile.ImportResult result = OrderDataFile.Import(DispatchHelpers.NewService(), Write("[]"));

        Assert.Equal(0, result.Imported);
        Assert.Equal(0, result.Skipped);
    }

    [Fact]
    public void Import_Undo_DeshaceCadaPedidoImportado()
    {
        LogisticsService service = DispatchHelpers.NewService();
        OrderDataFile.Import(service, OrderDataFile.SampleFilePath);

        for (int i = 0; i < 48; i++)
            Assert.NotNull(service.UndoLastAction());

        Assert.Null(service.UndoLastAction());
        Assert.Equal(0, service.IndexedPackageCount);
        Assert.Equal(0, service.QueuedOrderCount);
    }

    [Fact]
    public void ExportarEImportar_ConservaLosDatos()
    {
        LogisticsService original = DispatchHelpers.NewService();
        OrderDataFile.Import(original, OrderDataFile.SampleFilePath);
        string path = Path.Combine(_folder, "salida.json");

        int written = OrderDataFile.Export(original, path);
        LogisticsService copy = DispatchHelpers.NewService();
        OrderDataFile.ImportResult result = OrderDataFile.Import(copy, path);

        Assert.Equal(48, written);
        Assert.Equal(48, result.Imported);
        Assert.Equal(0, result.Skipped);
        var (orders, count) = original.GetAllOrders();
        for (int i = 0; i < count; i++)
        {
            var found = copy.FindPackageByTracking(orders[i].Packages[0].TrackingNumber);
            Assert.NotNull(found);
            Assert.Equal(orders[i].Packages[0].WeightKg, found!.WeightKg);
            Assert.Equal(orders[i].Packages[0].Priority, found.Priority);
            Assert.Equal(orders[i].DestinationNodeId, copy.FindOrderById(orders[i].OrderId)!.DestinationNodeId);
        }
    }

    [Fact]
    public void Export_SinPedidos_EscribeArregloVacio()
    {
        string path = Path.Combine(_folder, "vacio.json");

        Assert.Equal(0, OrderDataFile.Export(DispatchHelpers.NewService(), path));
        Assert.Equal("[]", File.ReadAllText(path).Trim());
    }
}
