using Logistics_Management_System.Config;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Benchmarks;

/// <summary>
/// Genera arreglos de <see cref="Package"/> con datos aleatorios para el banco de pruebas y las pruebas
/// unitarias. Cada llamada usa una semilla derivada de la cantidad pedida, así que el arreglo de un tamaño es
/// siempre el mismo sin importar qué se haya generado antes. NO usa System.Collections.Generic ni System.Linq.
/// </summary>
public sealed class RandomPackageGenerator
{
    private const int SeedMultiplier = 397;   // primo para dispersar semillas de tamaños cercanos

    private readonly GeneratorConfig _config;

    /// <param name="config">Parámetros de generación; por omisión, los de la configuración.</param>
    public RandomPackageGenerator(GeneratorConfig? config = null) => _config = config ?? new GeneratorConfig();

    /// <summary>
    /// Genera un arreglo de <paramref name="count"/> paquetes con datos aleatorios reproducibles.
    /// Los números de guía son únicos con formato "TRK-XXXXXXXXXX". Complejidad: O(n).
    /// </summary>
    /// <param name="count">Cantidad de paquetes a generar.</param>
    /// <returns>Arreglo de paquetes generados.</returns>
    public Package[] Generate(int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count), "La cantidad de paquetes no puede ser negativa.");

        Random rng = new(unchecked(_config.Seed * SeedMultiplier ^ count));
        Package[] packages = new Package[count];

        for (int i = 0; i < count; i++)
        {
            string trackingNumber = TrackingNumberFor(i);
            string description = _config.Descriptions[rng.Next(_config.Descriptions.Length)];
            double weightKg = Math.Round(_config.MinWeightKg + rng.NextDouble() * _config.WeightSpanKg,
                                         _config.WeightDecimals);
            string postalCode = rng.Next(_config.PostalCodeMin, _config.PostalCodeMaxExclusive).ToString();
            ShipmentPriority priority = rng.Next(_config.PriorityOutcomes) < _config.ExpressOutcomes
                ? ShipmentPriority.Express
                : ShipmentPriority.Standard;

            packages[i] = new Package(trackingNumber, description, weightKg, postalCode, priority);
        }

        // Mezcla Fisher-Yates para evitar orden ascendente estricto de guías al insertar en el ABB
        for (int i = count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (packages[i], packages[j]) = (packages[j], packages[i]);
        }

        return packages;
    }

    /// <summary>Número de guía del paquete con el índice indicado (antes de la mezcla). O(1).</summary>
    public static string TrackingNumberFor(int index) => $"TRK-{index:D10}";
}
