using Logistics_Management_System.Config;
using System.Globalization;
using Logistics_Management_System.Benchmarks;
using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Tests.Benchmarks;

public class BenchmarksTests
{
    private static readonly int[] Sizes = new BenchmarkConfig().Sizes;

    [Fact]
    public void RandomPackageGenerator_Generate_CantidadNegativa_LanzaArgumentOutOfRangeException()
    {
        RandomPackageGenerator generator = new();

        Assert.Throws<ArgumentOutOfRangeException>(() => generator.Generate(-1));
    }

    [Fact]
    public void RandomPackageGenerator_Generate_10k_ProduceGuiasUnicasMezcladas()
    {
        RandomPackageGenerator generator = new();
        Package[] packages = generator.Generate(Sizes[0]);

        Assert.Equal(Sizes[0], packages.Length);

        HashSet<string> seen = new(packages.Length);
        bool anyOutOfOrder = false;
        for (int i = 0; i < packages.Length; i++)
        {
            Assert.True(seen.Add(packages[i].TrackingNumber));
            if (i > 0 && string.CompareOrdinal(packages[i - 1].TrackingNumber, packages[i].TrackingNumber) > 0)
                anyOutOfOrder = true;
        }

        Assert.True(anyOutOfOrder);
    }

    [Fact]
    public void PerformanceBenchmarkRunner_RunAll_Completa10k50k100kSinDesbordamiento()
    {
        PerformanceBenchmarkRunner runner = new();
        PerformanceBenchmarkRunner.BenchmarkResult[] results = runner.RunAll();

        // Por tamaño: QuickSort por peso, por código postal, por prioridad y ABB (4 × 3 = 12).
        Assert.Equal(12, results.Length);
        int[] sizes = Sizes;
        for (int s = 0; s < sizes.Length; s++)
        {
            for (int k = 0; k < 4; k++)
                Assert.Equal(sizes[s], results[s * 4 + k].RecordCount);

            Assert.Equal(PerformanceBenchmarkRunner.QuickSortTestName,         results[s * 4].TestName);
            Assert.Equal(PerformanceBenchmarkRunner.QuickSortPostalTestName,   results[s * 4 + 1].TestName);
            Assert.Equal(PerformanceBenchmarkRunner.QuickSortPriorityTestName, results[s * 4 + 2].TestName);
            Assert.Equal(PerformanceBenchmarkRunner.AbbInsertSearchTestName,   results[s * 4 + 3].TestName);
        }

        foreach (var result in results)
        {
            Assert.True(result.WallClockMs >= 0);
            Assert.True(result.CpuTimeMs >= 0);
            Assert.True(result.AllocatedBytes >= 0);
        }
    }

    [Fact]
    public void RunAll_CuentaComparacionesDeQuickSortEntreNyNLogN()
    {
        var results = new PerformanceBenchmarkRunner().RunAll();

        for (int s = 0; s < 3; s++)
        {
            // Peso y código postal tienen casi todos los valores distintos: ~1.2·n·log₂n.
            foreach (int k in new[] { 0, 1 })
            {
                var r = results[s * 4 + k];
                double nLogN = r.RecordCount * Math.Log2(r.RecordCount);
                Assert.NotNull(r.Comparisons);
                Assert.InRange((double)r.Comparisons!.Value, r.RecordCount, 2.0 * nLogN);
            }

            // La prioridad solo tiene 2 valores: la partición de 3 vías la resuelve en pocas pasadas.
            var priority = results[s * 4 + 2];
            Assert.InRange((double)priority.Comparisons!.Value, priority.RecordCount, 10.0 * priority.RecordCount);

            // La inserción en el ABB no cuenta comparaciones.
            Assert.Null(results[s * 4 + 3].Comparisons);
        }
    }

    [Fact]
    public void RunAll_MideBytesAsignados_QuickSortInPlaceNoAsignaYElAbbSi()
    {
        var results = new PerformanceBenchmarkRunner().RunAll();

        for (int s = 0; s < 3; s++)
        {
            // QuickSort ordena in-place: sin arreglos ni objetos nuevos (margen para la lambda y el boxing del criterio).
            Assert.True(results[s * 4].AllocatedBytes < 1024,
                $"QuickSort asignó {results[s * 4].AllocatedBytes} bytes");

            // El ABB crea un nodo por paquete: al menos ~32 bytes por registro.
            var abb = results[s * 4 + 3];
            Assert.True(abb.AllocatedBytes > 32L * abb.RecordCount,
                $"ABB asignó solo {abb.AllocatedBytes} bytes para {abb.RecordCount} registros");
        }
    }

    [Fact]
    public void RunAll_Ordena3CriteriosConLosMismosDatos_YElTiempoCreceConN()
    {
        var results = new PerformanceBenchmarkRunner().RunAll();

        for (int k = 0; k < 3; k++)
        {
            Assert.True(results[8 + k].RecordCount > results[k].RecordCount);
            // Más registros implican más comparaciones con el mismo criterio.
            Assert.True(results[8 + k].Comparisons > results[k].Comparisons);
        }
    }

    [Fact]
    public void RunPriorityQueue_MideInsercionYExtraccionCompletasPorTamano()
    {
        var results = new PerformanceBenchmarkRunner().RunPriorityQueue();

        Assert.Equal(Sizes.Length, results.Length);
        for (int s = 0; s < Sizes.Length; s++)
        {
            var r = results[s];
            Assert.Equal(PerformanceBenchmarkRunner.PriorityQueueTestName, r.TestName);
            Assert.Equal(Sizes[s], r.RecordCount);
            Assert.InRange((double)r.Comparisons!.Value, Sizes[s], 3.0 * Sizes[s] * Math.Log2(Sizes[s]));
            Assert.True(r.AllocatedBytes > 0);
        }
    }

    [Fact]
    public void CsvBenchmarkExporter_Export_UsaPuntoDecimalInvarianteEnCulturaConComa()
    {
        CultureInfo previousCulture = CultureInfo.CurrentCulture;
        string tempFile = Path.Combine(Path.GetTempPath(), $"bench_test_{Guid.NewGuid():N}.csv");

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("es-ES");

            PerformanceBenchmarkRunner runner = new();
            var results = new[] { runner.RunAll()[0] };

            CsvBenchmarkExporter exporter = new();
            exporter.Export(results, tempFile);

            string[] lines = File.ReadAllLines(tempFile);
            Assert.Equal(2, lines.Length);
            Assert.Equal("Prueba,Registros,Tiempo Real (ms),Tiempo CPU (ms),Comparaciones,Bytes Asignados,Fecha", lines[0]);

            // Debe tener exactamente 7 columnas separadas por coma (6 comas)
            int commaCount = lines[1].Count(c => c == ',');
            Assert.Equal(6, commaCount);

            // Comparaciones y bytes se escriben con cifras enteras invariantes (sin separador de miles).
            string[] cells = lines[1].Split(',');
            Assert.True(long.TryParse(cells[4], NumberStyles.None, CultureInfo.InvariantCulture, out long cmp) && cmp > 0);
            Assert.True(long.TryParse(cells[5], NumberStyles.None, CultureInfo.InvariantCulture, out _));
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }
}

public class SearchComparisonBenchmarkTests
{
    private static readonly int[] Sizes = new BenchmarkConfig().Sizes;

    [Fact]
    public void RunSearchComparison_Devuelve2ResultadosPorTamano_ConElOrdenEsperado()
    {
        var results = new PerformanceBenchmarkRunner().RunSearchComparison(keysPerSize: 100);

        Assert.Equal(6, results.Length);
        int[] sizes = Sizes;
        for (int s = 0; s < sizes.Length; s++)
        {
            Assert.StartsWith(PerformanceBenchmarkRunner.AbbSearchTestName, results[s * 2].TestName);
            Assert.StartsWith(PerformanceBenchmarkRunner.SequentialSearchTestName, results[s * 2 + 1].TestName);
            Assert.Equal(sizes[s], results[s * 2].RecordCount);
            Assert.Equal(sizes[s], results[s * 2 + 1].RecordCount);
        }
    }

    [Fact]
    public void RunSearchComparison_Con100kRegistros_ElABBEsMasRapidoQueLaBusquedaSecuencial()
    {
        var results = new PerformanceBenchmarkRunner().RunSearchComparison(keysPerSize: 200);

        double abb = results[4].WallClockMs;
        double sequential = results[5].WallClockMs;
        Assert.True(abb < sequential, $"ABB {abb:F3} ms vs secuencial {sequential:F3} ms");
    }

    [Fact]
    public void RunSearchComparison_CuentaComparaciones_AbbLogaritmicoYSecuencialLineal()
    {
        const int keys = 100;
        var results = new PerformanceBenchmarkRunner().RunSearchComparison(keysPerSize: keys);
        int[] sizes = Sizes;

        for (int s = 0; s < sizes.Length; s++)
        {
            int n = sizes[s];
            long abb = results[s * 2].Comparisons!.Value;
            long seq = results[s * 2 + 1].Comparisons!.Value;

            // AVL: altura ≤ 1.44·log₂n, así que cada búsqueda cuesta como mucho eso.
            Assert.InRange(abb, keys, (long)(keys * 1.45 * Math.Log2(n + 2)));

            // Secuencial: la guía k·step está en la posición k·step, o sea k·step + 1 comparaciones.
            int step = Math.Max(1, n / keys);
            long expected = 0;
            for (int k = 0; k < keys; k++) expected += (long)k * step + 1;
            Assert.Equal(expected, seq);
            Assert.True(seq > abb);
        }
    }

    [Fact]
    public void RunSearchComparison_MideBytes_BusquedaNoAsigna()
    {
        var results = new PerformanceBenchmarkRunner().RunSearchComparison(keysPerSize: 100);

        foreach (var r in results)
            Assert.True(r.AllocatedBytes < 1024, $"{r.TestName} asignó {r.AllocatedBytes} bytes");
    }

    [Fact]
    public void RunSearchComparison_CantidadDeGuiasInvalida_LanzaArgumentOutOfRangeException() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PerformanceBenchmarkRunner().RunSearchComparison(0));
}
