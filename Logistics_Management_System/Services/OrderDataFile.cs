using System.Text.Json;
using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Services;

/// <summary>
/// Importa y exporta pedidos en un archivo JSON.
/// System.Text.Json solo convierte texto en objetos planos (DTO); no sustituye a ninguna
/// estructura de datos del sistema: cada pedido importado pasa por
/// <see cref="LogisticsService.RegisterOrder"/> y entra al AVL, al buffer, a la cola y a la auditoría.
/// Un renglón inválido se omite y se informa, sin detener la importación.
/// </summary>
public static class OrderDataFile
{
    /// <summary>Formato plano de un renglón del archivo.</summary>
    public sealed class OrderRecord
    {
        public string Customer { get; set; } = "";
        public string Address { get; set; } = "";
        public int? DestinationNode { get; set; }
        public int? OriginNode { get; set; }
        public string TrackingNumber { get; set; } = "";
        public string Description { get; set; } = "";
        public double WeightKg { get; set; }
        public string Priority { get; set; } = "";
    }

    /// <summary>Resultado de una importación: cuántos entraron y por qué se omitió el resto.</summary>
    public sealed class ImportResult
    {
        public int Imported { get; internal set; }
        public int Skipped => Reasons.Length;
        public string[] Reasons { get; internal set; } = Array.Empty<string>();
    }

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    /// <summary>Carpeta y nombre del archivo de ejemplo que se distribuye con la aplicación.</summary>
    public static string SampleFilePath =>
        Path.Combine(AppContext.BaseDirectory, "Data", "pedidos_ejemplo.json");

    /// <summary>Registra en el sistema los pedidos del archivo.</summary>
    /// <exception cref="FileNotFoundException">Si el archivo no existe.</exception>
    /// <exception cref="InvalidDataException">Si el contenido no es un arreglo JSON de pedidos.</exception>
    public static ImportResult Import(LogisticsService service, string path)
    {
        ArgumentNullException.ThrowIfNull(service);
        if (!File.Exists(path))
            throw new FileNotFoundException("No se encontró el archivo de pedidos.", path);

        OrderRecord[] records;
        try
        {
            records = JsonSerializer.Deserialize<OrderRecord[]>(File.ReadAllText(path), Options)
                      ?? Array.Empty<OrderRecord>();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("El archivo no tiene el formato esperado (arreglo JSON de pedidos).", ex);
        }

        string[] reasons = new string[records.Length];
        int skipped = 0, imported = 0;

        for (int i = 0; i < records.Length; i++)
        {
            OrderRecord? r = records[i];
            string? problem = Validate(r, service);
            if (problem is null)
            {
                try
                {
                    service.RegisterOrder(r!.Customer.Trim(), r.Address.Trim(), r.DestinationNode!.Value,
                                          r.TrackingNumber.Trim().ToUpperInvariant(), r.Description.Trim(),
                                          r.WeightKg, ParsePriority(r.Priority), r.OriginNode);
                    imported++;
                    continue;
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
                {
                    problem = ex is InvalidOperationException
                        ? "la guía ya está registrada"
                        : "datos inválidos";
                }
            }
            reasons[skipped++] = $"Renglón {i + 1}: {problem}";
        }

        string[] trimmed = new string[skipped];
        for (int i = 0; i < skipped; i++)
            trimmed[i] = reasons[i];

        return new ImportResult { Imported = imported, Reasons = trimmed };
    }

    /// <summary>Guarda el catálogo actual (un renglón por pedido, con su primer paquete).</summary>
    public static int Export(LogisticsService service, string path)
    {
        ArgumentNullException.ThrowIfNull(service);
        var (orders, count) = service.GetAllOrders();

        OrderRecord[] records = new OrderRecord[count];
        int written = 0;
        for (int i = 0; i < count; i++)
        {
            Order order = orders[i];
            if (order.PackageCount == 0) continue;

            Package package = order.Packages[0];
            records[written++] = new OrderRecord
            {
                Customer       = order.Customer.FullName,
                Address        = order.Customer.Address,
                DestinationNode = order.DestinationNodeId,
                OriginNode     = order.OriginNodeId,
                TrackingNumber = package.TrackingNumber,
                Description    = package.Description,
                WeightKg       = package.WeightKg,
                Priority       = package.Priority.ToString()
            };
        }

        OrderRecord[] exact = new OrderRecord[written];
        for (int i = 0; i < written; i++)
            exact[i] = records[i];

        File.WriteAllText(path, JsonSerializer.Serialize(exact, Options));
        return written;
    }

    private static string? Validate(OrderRecord? r, LogisticsService service)
    {
        if (r is null)                                        return "renglón vacío";
        if (string.IsNullOrWhiteSpace(r.Customer))            return "falta el cliente";
        if (string.IsNullOrWhiteSpace(r.TrackingNumber))      return "falta el número de guía";
        if (!(r.WeightKg > 0) || double.IsInfinity(r.WeightKg)) return "el peso debe ser mayor que cero";
        if (!TryParsePriority(r.Priority, out _))             return "prioridad desconocida (use Express o Standard)";
        if (r.DestinationNode is null)                        return "falta el nodo de destino (destinationNode)";
        if (service.FindDeliveryPoint(r.DestinationNode.Value) is null)
            return $"el destino {r.DestinationNode.Value} no existe o no es un punto de entrega";
        if (r.OriginNode is { } origin && Array.IndexOf(service.GetDistributionCenters(), origin) < 0)
            return $"el origen {origin} no es un centro de distribución";
        r.Address     ??= "";
        r.Description ??= "";
        return null;
    }

    private static bool TryParsePriority(string? text, out ShipmentPriority priority) =>
        Enum.TryParse(text?.Trim(), ignoreCase: true, out priority) && Enum.IsDefined(priority);

    private static ShipmentPriority ParsePriority(string text) =>
        Enum.Parse<ShipmentPriority>(text.Trim(), ignoreCase: true);
}
