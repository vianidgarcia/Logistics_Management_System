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

    /// <summary>Formato plano de un vértice agregado a la red. <c>Id</c> es su posición en el grafo.</summary>
    public sealed class NodeRecord
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public string PostalCode { get; set; } = "";
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// <summary>Respaldo completo: los vértices agregados y los pedidos.</summary>
    public sealed class BackupFile
    {
        public NodeRecord[]? Nodes { get; set; }
        public OrderRecord[]? Orders { get; set; }
    }

    /// <summary>Resultado de una importación: cuántos entraron y por qué se omitió el resto.</summary>
    public sealed class ImportResult
    {
        public int Imported { get; internal set; }
        public int Skipped => Reasons.Length;
        public string[] Reasons { get; internal set; } = Array.Empty<string>();

        /// <summary>Vértices nuevos creados por el archivo.</summary>
        public int NodesImported { get; internal set; }

        /// <summary>Vértices del archivo que no se pudieron crear, con el motivo. Los que ya existían no cuentan.</summary>
        public string[] NodeReasons { get; internal set; } = Array.Empty<string>();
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

    /// <summary>
    /// Registra en el sistema los vértices y los pedidos del archivo, en ese orden: los vértices se crean primero
    /// para que los pedidos puedan referirlos. El archivo puede ser un arreglo de pedidos o un objeto con
    /// <c>nodes</c> y <c>orders</c>.
    /// </summary>
    /// <exception cref="FileNotFoundException">Si el archivo no existe.</exception>
    /// <exception cref="InvalidDataException">Si el contenido no es un arreglo JSON de pedidos.</exception>
    public static ImportResult Import(LogisticsService service, string path)
    {
        ArgumentNullException.ThrowIfNull(service);
        if (!File.Exists(path))
            throw new FileNotFoundException("No se encontró el archivo de pedidos.", path);

        OrderRecord[] records;
        NodeRecord[] nodes;
        try
        {
            string text = File.ReadAllText(path);
            if (text.TrimStart().StartsWith('{'))
            {
                BackupFile backup = JsonSerializer.Deserialize<BackupFile>(text, Options) ?? new BackupFile();
                if (backup.Nodes is null && backup.Orders is null)
                    throw new JsonException("El objeto no tiene nodes ni orders.");
                records = backup.Orders ?? Array.Empty<OrderRecord>();
                nodes = backup.Nodes ?? Array.Empty<NodeRecord>();
            }
            else
            {
                records = JsonSerializer.Deserialize<OrderRecord[]>(text, Options) ?? Array.Empty<OrderRecord>();
                nodes = Array.Empty<NodeRecord>();
            }
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(
                "El archivo no tiene el formato esperado (arreglo JSON de pedidos u objeto con nodes y orders).", ex);
        }

        (int nodesImported, string[] nodeReasons) = ImportNodes(service, nodes);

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

        return new ImportResult { Imported = imported, Reasons = trimmed, NodesImported = nodesImported, NodeReasons = nodeReasons };
    }

    /// <summary>
    /// Crea los vértices del archivo que la red aún no tiene. Un vértice cuyo id ya existe con el mismo nombre
    /// se da por presente (importar dos veces no duplica); si el id existe con otro nombre, o salta un id libre,
    /// se omite con su motivo.
    /// </summary>
    private static (int Imported, string[] Reasons) ImportNodes(LogisticsService service, NodeRecord?[] nodes)
    {
        string[] reasons = new string[nodes.Length];
        int skipped = 0, imported = 0;
        DataStructures.WeightedGraph graph = service.LogisticsGraph;

        for (int i = 0; i < nodes.Length; i++)
        {
            NodeRecord? n = nodes[i];
            string? problem = null;
            if (n is null) problem = "renglón vacío";
            else if (n.Id < graph.VertexCount)
            {
                if (!string.Equals(graph.GetNode(n.Id).Name, (n.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
                    problem = $"el punto {n.Id} ya existe con otro nombre («{graph.GetNode(n.Id).Name}»)";
                else continue;
            }
            else if (n.Id > graph.VertexCount)
                problem = $"el id {n.Id} no es el siguiente libre ({graph.VertexCount}); falta un punto anterior";
            else if (!Enum.TryParse(n.Type?.Trim(), ignoreCase: true, out LogisticsNodeType type) || !Enum.IsDefined(type))
                problem = "tipo desconocido (use DistributionCenter o DeliveryPoint)";
            else
            {
                try
                {
                    service.AddVertex(n.Name ?? "", type, n.X, n.Y, n.PostalCode ?? "");
                    imported++;
                    continue;
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
                {
                    problem = ex.Message;
                }
            }
            reasons[skipped++] = $"Punto {i + 1}: {problem}";
        }

        string[] trimmed = new string[skipped];
        for (int i = 0; i < skipped; i++) trimmed[i] = reasons[i];
        return (imported, trimmed);
    }

    /// <summary>
    /// Guarda el catálogo actual (un renglón por pedido, con su primer paquete). Si la red tiene vértices
    /// agregados, el archivo es un objeto con <c>nodes</c> y <c>orders</c>; si no, un arreglo de pedidos.
    /// </summary>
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

        LogisticsNode[] added = service.GetAddedVertices();
        if (added.Length == 0)
        {
            File.WriteAllText(path, JsonSerializer.Serialize(exact, Options));
            return written;
        }

        NodeRecord[] nodeRecords = new NodeRecord[added.Length];
        for (int i = 0; i < added.Length; i++)
            nodeRecords[i] = new NodeRecord
            {
                Id = added[i].NodeId, Name = added[i].Name, Type = added[i].NodeType.ToString(),
                PostalCode = added[i].PostalCode, X = added[i].MapX, Y = added[i].MapY
            };
        File.WriteAllText(path, JsonSerializer.Serialize(new BackupFile { Nodes = nodeRecords, Orders = exact }, Options));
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
