using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Config;

/// <summary>
/// Configuración única de negocio del sistema. Cada sección es una clase tipada con propiedades simples y
/// arreglos; los valores por omisión son los del programa. Las pruebas pueden construir una configuración
/// propia sobrescribiendo solo lo que necesiten. Los valores visuales están en la clase de tema de la UI.
/// </summary>
public sealed class AppConfig
{
    /// <summary>Peso total, en kg, a partir del cual un pedido es de carga especial.</summary>
    public const double SpecialLoadMinWeightKg = 30;

    /// <summary>Flota de demostración, en orden de alta.</summary>
    public VehicleConfig[] Fleet { get; init; } =
    {
        new("VEH-001", "ABC-1234", 500.0, 50, StartNodeId: 0),
        new("VEH-002", "DEF-5678", 300.0, 30, StartNodeId: 2),
        new("VEH-003", "GHI-9012", 150.0, 15, StartNodeId: 0)
    };

    /// <summary>Recepción y cola de despacho.</summary>
    public DispatchConfig Dispatch { get; init; } = new();

    /// <summary>Depósito y velocidad de las rutas.</summary>
    public RoutingConfig Routing { get; init; } = new();

    /// <summary>Red logística de ejemplo.</summary>
    public NetworkConfig Network { get; init; } = new();

    /// <summary>Banco de pruebas de rendimiento.</summary>
    public BenchmarkConfig Benchmark { get; init; } = new();

    /// <summary>Generador de paquetes aleatorios.</summary>
    public GeneratorConfig Generator { get; init; } = new();

    /// <summary>Estimaciones de memoria de los buffers de recepción.</summary>
    public BufferMemoryConfig BufferMemory { get; init; } = new();
}

/// <summary>Datos de alta de un vehículo; <paramref name="StartNodeId"/> es el centro donde empieza.</summary>
public sealed record VehicleConfig(string VehicleId, string LicensePlate, double MaxWeightKg, int MaxOrderCount,
                                   int StartNodeId = 0);

/// <summary>Parámetros de la recepción y la cola de despacho.</summary>
public sealed class DispatchConfig
{
    /// <summary>Capacidad inicial del montículo de despacho (crece por duplicación).</summary>
    public int InitialHeapCapacity { get; init; } = 32;

    /// <summary>Capacidad del buffer de recepción estático.</summary>
    public int ReceptionCapacity { get; init; } = 64;
}

/// <summary>Parámetros del ruteo.</summary>
public sealed class RoutingConfig
{
    /// <summary>Nodo desde donde salen los vehículos.</summary>
    public int DepotNodeId { get; init; } = 0;

    /// <summary>
    /// Velocidad media constante con la que se estima el tiempo de una hoja de ruta, en km/h.
    /// Es una simplificación: no considera tráfico, paradas ni descarga.
    /// </summary>
    public double AverageSpeedKmh { get; init; } = 40;
}

/// <summary>
/// Un nodo de la red; su identificador es su posición en <see cref="NetworkConfig.Nodes"/>.
/// <paramref name="X"/> e <paramref name="Y"/> son su posición en el mapa, de 0 a 1.
/// </summary>
public sealed record NodeConfig(string Name, LogisticsNodeType Type, string PostalCode, double X = 0, double Y = 0);

/// <summary>Un tramo de la red, con su distancia en km.</summary>
public sealed record RoadConfig(int From, int To, double DistanceKm, bool Bidirectional = true);

/// <summary>
/// Red de ejemplo: 11 nodos (centros, almacenes y 7 puntos de entrega) y 16 tramos: 15 de doble sentido y una
/// calle de un solo sentido (Almacén Oeste → Punto F), es decir 31 aristas en las listas de adyacencia.
/// El Punto H (nodo 10) no tiene ningún tramo: sirve para demostrar el caso de grafo no conexo.
/// </summary>
public sealed class NetworkConfig
{
    /// <summary>Capacidad inicial de los arreglos del grafo; al llenarse se duplica.</summary>
    public int InitialVertexCapacity { get; init; } = 16;

    /// <summary>Máximo de vértices que admite la red (los de ejemplo más los que se agreguen).</summary>
    public int MaxVertices { get; init; } = 30;

    /// <summary>Máximo de caracteres del nombre de un vértice.</summary>
    public int MaxVertexNameLength { get; init; } = 30;

    /// <summary>Nodos de la red.</summary>
    public NodeConfig[] Nodes { get; init; } =
    {
        new("Centro Norte",  LogisticsNodeType.DistributionCenter, "25000", 0.02, 0.30),
        new("Almacén Este",  LogisticsNodeType.Warehouse,          "25100", 0.30, 0.30),
        new("Centro Sur",    LogisticsNodeType.DistributionCenter, "25200", 0.02, 0.84),
        new("Punto A",       LogisticsNodeType.DeliveryPoint,      "25700", 0.43, 0.00),
        new("Punto B",       LogisticsNodeType.DeliveryPoint,      "25710", 0.76, 0.02),
        new("Almacén Oeste", LogisticsNodeType.Warehouse,          "25300", 0.33, 0.78),
        new("Punto C",       LogisticsNodeType.DeliveryPoint,      "25720", 0.75, 0.60),
        new("Punto D",       LogisticsNodeType.DeliveryPoint,      "25730", 0.60, 0.38),
        new("Punto E",       LogisticsNodeType.DeliveryPoint,      "25740", 0.94, 0.86),
        new("Punto F",       LogisticsNodeType.DeliveryPoint,      "25750", 0.60, 1.00),
        new("Punto H",       LogisticsNodeType.DeliveryPoint,      "25799", 0.99, 0.32)
    };

    /// <summary>Tramos, de izquierda a derecha: centros, almacenes y puntos de entrega.</summary>
    public RoadConfig[] Roads { get; init; } =
    {
        new(0, 1, 10),
        new(0, 2, 20),
        new(2, 5, 12),
        new(1, 5,  9),
        new(1, 3,  5),
        new(1, 4, 12),
        new(1, 7, 15),
        new(5, 7, 10),
        new(5, 6,  8),
        new(5, 8, 11),
        new(5, 9, 13, Bidirectional: false),
        new(3, 4,  8),
        new(4, 7,  4),
        new(7, 6,  5),
        new(8, 9,  4),
        new(6, 8,  6)
    };
}

/// <summary>Parámetros del banco de pruebas.</summary>
public sealed class BenchmarkConfig
{
    /// <summary>Cantidades de registros que se miden, de menor a mayor.</summary>
    public int[] Sizes { get; init; } = { 10_000, 50_000, 100_000 };

    /// <summary>Repeticiones de cada medición; se reporta la mediana.</summary>
    public int Repetitions { get; init; } = 3;

    /// <summary>Guías que se buscan en cada tamaño al comparar el ABB con la búsqueda secuencial.</summary>
    public int SearchKeysPerSize { get; init; } = 500;

    /// <summary>En la prueba de inserción y búsqueda se busca una guía cada <c>n / divisor</c> registros.</summary>
    public int AbbSearchStepDivisor { get; init; } = 100;

    /// <summary>Registros del calentamiento del JIT.</summary>
    public int WarmUpSize { get; init; } = 100;
}

/// <summary>Parámetros del generador de paquetes aleatorios.</summary>
public sealed class GeneratorConfig
{
    /// <summary>Semilla base; cada tamaño deriva de ella la suya.</summary>
    public int Seed { get; init; } = 42;

    /// <summary>Peso mínimo en kg.</summary>
    public double MinWeightKg { get; init; } = 0.1;

    /// <summary>Amplitud del peso en kg: el máximo es el mínimo más este valor (50 kg).</summary>
    public double WeightSpanKg { get; init; } = 49.9;

    /// <summary>Decimales del peso.</summary>
    public int WeightDecimals { get; init; } = 1;

    /// <summary>Código postal mínimo (incluido).</summary>
    public int PostalCodeMin { get; init; } = 10000;

    /// <summary>Código postal máximo (excluido).</summary>
    public int PostalCodeMaxExclusive { get; init; } = 99999;

    /// <summary>De cada <see cref="PriorityOutcomes"/> casos, cuántos son Express.</summary>
    public int ExpressOutcomes { get; init; } = 1;

    /// <summary>Casos posibles del sorteo de prioridad (1 de 2 es mitad Express, mitad Standard).</summary>
    public int PriorityOutcomes { get; init; } = 2;

    /// <summary>Catálogo de descripciones.</summary>
    public string[] Descriptions { get; init; } =
    {
        "Electrónica", "Ropa", "Libros", "Herramientas", "Juguetes",
        "Alimentos", "Medicamentos", "Papelería", "Muebles", "Deportes"
    };
}

/// <summary>
/// Bytes de sobrecarga usados para estimar el consumo de memoria de los buffers de recepción. Son
/// ESTIMACIONES del entorno .NET de 64 bits, no mediciones: justifican la comparación entre el buffer
/// estático (reserva todo de una vez) y el dinámico (paga un nodo por pedido).
/// </summary>
public sealed class BufferMemoryConfig
{
    /// <summary>Estimación del encabezado del buffer circular, sus campos y el encabezado del arreglo.</summary>
    public int CircularOverheadBytes { get; init; } = 32;

    /// <summary>Estimación del encabezado y los campos de la cola enlazada.</summary>
    public int LinkedOverheadBytes { get; init; } = 40;

    /// <summary>Estimación del encabezado de cada nodo en el montículo administrado.</summary>
    public int LinkedNodeHeaderBytes { get; init; } = 16;
}
