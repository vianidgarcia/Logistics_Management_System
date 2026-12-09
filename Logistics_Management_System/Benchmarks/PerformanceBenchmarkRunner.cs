using Logistics_Management_System.Config;
using Logistics_Management_System.Algorithms;
using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Benchmarks;

/// <summary>
/// Ejecuta y mide el rendimiento de los algoritmos de ordenamiento y búsqueda
/// sobre los arreglos generados por <see cref="RandomPackageGenerator"/>.
/// Incluye calentamiento (warm-up) del JIT y mide tanto tiempo real (wall-clock)
/// como tiempo de CPU usando <see cref="Stopwatch"/> y
/// <see cref="Process.GetCurrentProcess()"/>.
/// </summary>
public sealed class PerformanceBenchmarkRunner
{

    /// <summary>
    /// Resultado de un benchmark individual.
    /// </summary>
    public sealed class BenchmarkResult
    {
        public string   TestName          { get; }
        public int      RecordCount       { get; }
        public double   WallClockMs       { get; }
        public double   CpuTimeMs         { get; }

        /// <summary>
        /// Comparaciones entre elementos hechas por el algoritmo medido, o <c>null</c> si la
        /// prueba no las cuenta (por ejemplo, la inserción en el ABB).
        /// </summary>
        public long?    Comparisons       { get; }

        /// <summary>
        /// Bytes asignados en el montículo por el hilo actual durante la acción
        /// (<see cref="GC.GetAllocatedBytesForCurrentThread"/>), mediana de las repeticiones.
        /// </summary>
        public long     AllocatedBytes    { get; }

        internal BenchmarkResult(string testName, int recordCount,
                                 double wallClockMs, double cpuTimeMs,
                                 long? comparisons = null, long allocatedBytes = 0)
        {
            TestName       = testName;
            RecordCount    = recordCount;
            WallClockMs    = wallClockMs;
            CpuTimeMs      = cpuTimeMs;
            Comparisons    = comparisons;
            AllocatedBytes = allocatedBytes;
        }
        public override string ToString() =>
            $"{TestName} | {RecordCount:N0} reg | Tiempo: {WallClockMs:F2} ms | CPU: {CpuTimeMs:F2} ms"
          + (Comparisons is long c ? $" | Comparaciones: {c:N0}" : "")
          + $" | Asignado: {AllocatedBytes:N0} B";
    }
    private readonly BenchmarkConfig        _config;
    private readonly int                    _heapCapacity;
    private readonly RandomPackageGenerator _generator;
    private readonly PackageQuickSorter     _sorter    = new();

    /// <param name="config">Configuración; por omisión, la del programa.</param>
    public PerformanceBenchmarkRunner(AppConfig? config = null)
    {
        config ??= new AppConfig();
        _config = config.Benchmark;
        _heapCapacity = config.Dispatch.InitialHeapCapacity;
        _generator = new RandomPackageGenerator(config.Generator);
    }

    /// <summary>
    /// Ejecuta el banco de ordenamiento e índice sobre los tamaños de la configuración
    /// y devuelve los resultados como arreglo.
    /// Realiza calentamiento del JIT antes de las mediciones reales.
    /// </summary>
    /// <returns>Arreglo con todos los resultados del benchmark.</returns>
    public BenchmarkResult[] RunAll()
    {
        WarmUpJit();

        int[] sizes = _config.Sizes;
        BenchmarkResult[] results = new BenchmarkResult[sizes.Length * (SortCriteriaList.Length + 1)];
        int               index   = 0;

        for (int s = 0; s < sizes.Length; s++)
        {
            int      count    = sizes[s];
            Package[] packages = _generator.Generate(count);
            Package[] sortCopy = CopyArray(packages, count);

            // QuickSort por peso, código postal y prioridad sobre los mismos datos.
            for (int c = 0; c < SortCriteriaList.Length; c++)
            {
                PackageQuickSorter.SortCriteria criteria = SortCriteriaList[c];
                results[index++] = Measure(
                    SortTestName(criteria),
                    count,
                    () => _sorter.Sort(sortCopy, criteria),
                    setup: () => RestoreCopy(packages, sortCopy, count),
                    resetComparisons: _sorter.ResetComparisons,
                    readComparisons: () => _sorter.Comparisons
                );
            }
            results[index++] = Measure(
                AbbInsertSearchTestName,
                count,
                () =>
                {
                    PackageBinarySearchTree bst = new();
                    for (int i = 0; i < count; i++)
                        bst.Insert(packages[i]);
                    int step = Math.Max(1, count / _config.AbbSearchStepDivisor);
                    for (int i = 0; i < count; i += step)
                        bst.Search(packages[i].TrackingNumber);
                }
            );
        }

        return results;
    }
    /// <summary>Nombre de la prueba de ordenamiento en <see cref="RunAll"/>.</summary>
    public const string QuickSortTestName = "QuickSort (Peso)";

    /// <summary>Nombre de la prueba de QuickSort por código postal.</summary>
    public const string QuickSortPostalTestName = "QuickSort (Código postal)";

    /// <summary>Nombre de la prueba de QuickSort por prioridad.</summary>
    public const string QuickSortPriorityTestName = "QuickSort (Prioridad)";

    /// <summary>Nombre de la prueba de la cola de prioridad en <see cref="RunPriorityQueue"/>.</summary>
    public const string PriorityQueueTestName = "Cola de prioridad (insertar + extraer)";

    /// <summary>Nombre de la prueba combinada de inserción y búsqueda en el ABB de <see cref="RunAll"/>.</summary>
    public const string AbbInsertSearchTestName = "ABB Insert+Search";

    /// <summary>Criterios que ejecuta <see cref="RunAll"/>, en el orden de los resultados.</summary>
    private static readonly PackageQuickSorter.SortCriteria[] SortCriteriaList =
    {
        PackageQuickSorter.SortCriteria.WeightAscending,
        PackageQuickSorter.SortCriteria.PostalCodeAscending,
        PackageQuickSorter.SortCriteria.PriorityAscending
    };

    /// <summary>Nombre de la prueba de QuickSort para el criterio indicado.</summary>
    public static string SortTestName(PackageQuickSorter.SortCriteria criteria) => criteria switch
    {
        PackageQuickSorter.SortCriteria.PostalCodeAscending => QuickSortPostalTestName,
        PackageQuickSorter.SortCriteria.PriorityAscending   => QuickSortPriorityTestName,
        _                                                   => QuickSortTestName
    };

    /// <summary>
    /// Inserta todos los paquetes en el montículo mínimo (clave: peso) y los extrae todos, para cada tamaño de
    /// la configuración. Un resultado por tamaño. Complejidad: O(n log n) en tiempo y O(n) en memoria.
    /// </summary>
    public BenchmarkResult[] RunPriorityQueue()
    {
        WarmUpJit();

        int[] sizes = _config.Sizes;
        BenchmarkResult[] results = new BenchmarkResult[sizes.Length];
        for (int s = 0; s < sizes.Length; s++)
        {
            Package[] packages = _generator.Generate(sizes[s]);
            long comparisons = 0;
            results[s] = Measure(PriorityQueueTestName, sizes[s], () =>
            {
                MinHeapPriorityQueue<Package> queue = new(_heapCapacity);
                for (int i = 0; i < packages.Length; i++)
                    queue.Enqueue(packages[i], packages[i].WeightKg);
                while (!queue.IsEmpty)
                    queue.Dequeue();
                comparisons = queue.Comparisons;
            },
            readComparisons: () => comparisons);
        }
        return results;
    }

    /// <summary>Prefijo de la prueba de búsqueda en el ABB en <see cref="RunSearchComparison"/>.</summary>
    public const string AbbSearchTestName = "Búsqueda ABB";

    /// <summary>Prefijo de la prueba de búsqueda secuencial en <see cref="RunSearchComparison"/>.</summary>
    public const string SequentialSearchTestName = "Búsqueda secuencial";

    /// <summary>
    /// Compara la recuperación de las mismas guías en el ABB (O(log n)) y con una búsqueda
    /// secuencial clásica (O(n)) para cada tamaño de la configuración.
    /// La construcción del ABB queda fuera de la medición. Devuelve 2 resultados por tamaño:
    /// primero el ABB y después la búsqueda secuencial.
    /// </summary>
    /// <param name="keysPerSize">Guías que se buscan en cada tamaño; por omisión, las de la configuración.</param>
    public BenchmarkResult[] RunSearchComparison(int? keysPerSize = null)
    {
        int perSize = keysPerSize ?? _config.SearchKeysPerSize;
        if (perSize < 1) throw new ArgumentOutOfRangeException(nameof(keysPerSize));
        WarmUpJit();

        int[] sizes = _config.Sizes;
        BenchmarkResult[] results = new BenchmarkResult[sizes.Length * 2];
        LinearPackageSearcher linear = new();
        int index = 0;

        for (int s = 0; s < sizes.Length; s++)
        {
            int count = sizes[s];
            Package[] packages = _generator.Generate(count);

            PackageBinarySearchTree bst = new();
            for (int i = 0; i < count; i++)
                bst.Insert(packages[i]);

            // Guías repartidas a lo largo del arreglo para no favorecer a ningún método.
            int keys = Math.Min(perSize, count);
            int step = Math.Max(1, count / keys);
            string label = $"({keys} guías)";

            results[index++] = Measure($"{AbbSearchTestName} {label}", count, () =>
            {
                for (int k = 0; k < keys; k++)
                    bst.Search(packages[k * step].TrackingNumber);
            },
            resetComparisons: bst.ResetSearchComparisons,
            readComparisons: () => bst.SearchComparisons);

            results[index++] = Measure($"{SequentialSearchTestName} {label}", count, () =>
            {
                for (int k = 0; k < keys; k++)
                    linear.FindPackage(packages, count, packages[k * step].TrackingNumber);
            },
            resetComparisons: linear.ResetComparisons,
            readComparisons: () => linear.Comparisons);
        }

        return results;
    }

    /// <summary>
    /// Mide <paramref name="action"/> varias veces y devuelve la mediana de cada magnitud.
    /// <paramref name="setup"/> restablece el estado antes de cada repetición y no se cronometra.
    /// El tiempo de CPU del proceso avanza en pasos de unos 15 ms y suma el GC y el JIT,
    /// por eso una sola medición es poco confiable.
    /// </summary>
    private BenchmarkResult Measure(string testName, int recordCount, Action action, Action? setup = null,
                                    Action? resetComparisons = null, Func<long>? readComparisons = null)
    {
        double[] wall  = new double[_config.Repetitions];
        double[] cpu   = new double[_config.Repetitions];
        double[] bytes = new double[_config.Repetitions];
        long     comparisons = 0;

        for (int r = 0; r < _config.Repetitions; r++)
        {
            setup?.Invoke();
            resetComparisons?.Invoke();
            GC.Collect();
            GC.WaitForPendingFinalizers();

            Process   proc      = Process.GetCurrentProcess();
            proc.Refresh();
            TimeSpan  cpuBefore = proc.TotalProcessorTime;
            long      allocBefore = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch sw        = Stopwatch.StartNew();

            action();

            sw.Stop();
            bytes[r] = GC.GetAllocatedBytesForCurrentThread() - allocBefore;
            if (readComparisons is not null) comparisons = readComparisons();
            proc.Refresh();
            wall[r] = sw.Elapsed.TotalMilliseconds;
            cpu[r]  = (proc.TotalProcessorTime - cpuBefore).TotalMilliseconds;
        }

        // Las comparaciones son deterministas (mismos datos en cada repetición): vale la última.
        return new BenchmarkResult(testName, recordCount, Median(wall), Median(cpu),
                                   readComparisons is null ? null : comparisons,
                                   (long)Median(bytes));
    }

    /// <summary>Mediana de un arreglo pequeño, con ordenamiento por inserción (sin colecciones nativas).</summary>
    private static double Median(double[] values)
    {
        double[] sorted = new double[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            double v = values[i];
            int j = i - 1;
            while (j >= 0 && sorted[j] > v) { sorted[j + 1] = sorted[j]; j--; }
            sorted[j + 1] = v;
        }
        int mid = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[mid] : (sorted[mid - 1] + sorted[mid]) / 2.0;
    }

    private void WarmUpJit()
    {
        Package[] warmup = _generator.Generate(_config.WarmUpSize);
        _sorter.Sort(warmup, PackageQuickSorter.SortCriteria.WeightAscending);

        PackageBinarySearchTree bst = new();
        for (int i = 0; i < warmup.Length; i++)
            bst.Insert(warmup[i]);
        bst.Search(RandomPackageGenerator.TrackingNumberFor(_config.WarmUpSize / 2));
    }
    private static void RestoreCopy(Package[] source, Package[] target, int count)
    {
        for (int i = 0; i < count; i++)
            target[i] = source[i];
    }

    private Package[] CopyArray(Package[] source, int count)
    {
        Package[] copy = new Package[count];
        for (int i = 0; i < count; i++)
            copy[i] = source[i];
        return copy;
    }
}
