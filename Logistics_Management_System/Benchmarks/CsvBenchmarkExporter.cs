using System.Globalization;
using static Logistics_Management_System.Benchmarks.PerformanceBenchmarkRunner;

namespace Logistics_Management_System.Benchmarks;

/// <summary>
/// Exporta los resultados de un banco de pruebas a un archivo CSV estructurado.
/// Responsabilidad única: solo escribe el archivo, no ejecuta ni mide nada.
/// </summary>
public sealed class CsvBenchmarkExporter
{
    private const string CsvHeader =
        "Prueba,Registros,Tiempo Real (ms),Tiempo CPU (ms),Comparaciones,Bytes Asignados,Fecha";
    /// <summary>
    /// Serializa los resultados del benchmark en formato CSV y guarda el archivo
    /// en la ruta indicada. Si el archivo ya existe, lo sobreescribe.
    /// </summary>
    /// <param name="results">Arreglo de resultados a exportar.</param>
    /// <param name="filePath">Ruta completa del archivo CSV de salida.</param>
    /// <exception cref="IOException">Si ocurre un error al escribir el archivo.</exception>
    public void Export(BenchmarkResult[] results, string filePath)
    {
        ArgumentNullException.ThrowIfNull(results);
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("La ruta del archivo CSV no puede estar vacía.", nameof(filePath));

        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        StringBuilder sb        = new();
        string        timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        sb.AppendLine(CsvHeader);
        for (int i = 0; i < results.Length; i++)
        {
            BenchmarkResult r = results[i];
            string escapedName = r.TestName.Replace("\"", "\"\"");
            sb.AppendLine(
                $"\"{escapedName}\"," +
                $"{r.RecordCount.ToString(CultureInfo.InvariantCulture)}," +
                $"{r.WallClockMs.ToString("F4", CultureInfo.InvariantCulture)}," +
                $"{r.CpuTimeMs.ToString("F4", CultureInfo.InvariantCulture)}," +
                // Vacío cuando la prueba no cuenta comparaciones (p. ej. la inserción en el ABB).
                $"{(r.Comparisons is long c ? c.ToString(CultureInfo.InvariantCulture) : string.Empty)}," +
                $"{r.AllocatedBytes.ToString(CultureInfo.InvariantCulture)}," +
                $"\"{timestamp}\""
            );
        }
        File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
    }

    /// <summary>
    /// Genera un nombre de archivo CSV con la fecha y hora actuales
    /// para facilitar el versionado de los resultados.
    /// </summary>
    /// <returns>Nombre de archivo con formato "benchmark_YYYYMMDD_HHmmss.csv".</returns>
    public string GenerateFileName() =>
        $"benchmark_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
}
