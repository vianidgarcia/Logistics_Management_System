using Logistics_Management_System.Benchmarks;
using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Enums;
using Logistics_Management_System.Services;

namespace Logistics_Management_System.Tests.Config;

public class AppConfigTests
{
    [Fact]
    public void LogisticsService_UsaLaFlotaYLosParametrosDeUnaConfiguracionPropia()
    {
        LogisticsService service = LogisticsService.Create(new AppConfig
        {
            Fleet = new VehicleConfig[] { new("V-9", "ZZZ-999", 10, 1) },
            Dispatch = new DispatchConfig { ReceptionCapacity = 2 },
            Routing = new RoutingConfig { AverageSpeedKmh = 80 }
        });

        Assert.Equal(1, service.Fleet.Count);
        Assert.Equal("V-9", service.Fleet[0].VehicleId);
        Assert.Equal(2, service.ReceptionBufferCapacity);
        Assert.Equal(60, service.EstimateTravelMinutes(80));
    }

    [Fact]
    public void BenchmarkRunner_UsaLosTamanosDeLaConfiguracion()
    {
        PerformanceBenchmarkRunner runner = new(new AppConfig
        {
            Benchmark = new BenchmarkConfig { Sizes = new[] { 200 }, Repetitions = 1 }
        });

        var results = runner.RunSearchComparison(keysPerSize: 10);

        Assert.Equal(2, results.Length);
        Assert.Equal(200, results[0].RecordCount);
    }

    [Fact]
    public void Generador_UnMismoTamanoEsReproducibleSinImportarLasLlamadasPrevias()
    {
        RandomPackageGenerator used = new();
        used.Generate(500);

        var first = used.Generate(100);
        var second = new RandomPackageGenerator().Generate(100);

        for (int i = 0; i < first.Length; i++)
        {
            Assert.Equal(second[i].TrackingNumber, first[i].TrackingNumber);
            Assert.Equal(second[i].WeightKg, first[i].WeightKg);
            Assert.Equal(second[i].Priority, first[i].Priority);
        }
    }

    [Fact]
    public void Generador_RespetaLosRangosConfigurados()
    {
        GeneratorConfig config = new() { MinWeightKg = 5, WeightSpanKg = 1, ExpressOutcomes = 2 };

        foreach (var package in new RandomPackageGenerator(config).Generate(200))
        {
            Assert.InRange(package.WeightKg, 5, 6);
            Assert.Equal(ShipmentPriority.Express, package.Priority);
        }
    }
}
