using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

public sealed class Order
{
    public int OrderId { get; }
    public Customer Customer { get; }
    public Package[] Packages { get; private set; }
    public int PackageCount { get; private set; }
    public OrderStatus Status { get; private set; }

    /// <summary>
    /// Vehículo que lleva el pedido; se fija al cargarlo y se limpia al descargarlo.
    /// Evita buscar el pedido entre todos los vehículos (O(1) en lugar de O(v·p)).
    /// </summary>
    public Vehicle? AssignedVehicle { get; internal set; }
    public ShipmentPriority Priority { get; private set; }
    public DateTime CreatedAt { get; }

    /// <summary>
    /// Posición del pedido en el orden de salida de la cola (1 = el siguiente), o 0 si no está en la cola.
    /// La recalcula el servicio al consultar el catálogo; sirve para mostrar y ordenar por «Turno».
    /// </summary>
    public int DispatchTurn { get; internal set; }

    /// <summary>
    /// Indica si el pedido está físicamente en el buffer de recepción o en el montículo de despacho (también
    /// si está cancelado y aún no se descarta). Permite resolver el borrado perezoso en O(1). Solo lo
    /// actualiza el coordinador de despacho.
    /// </summary>
    public bool IsQueued { get; internal set; }

    /// <summary>Centro de distribución desde el que se despacha el pedido.</summary>
    public int OriginNodeId { get; }

    /// <summary>Nodo del grafo logístico (un punto de entrega) al que va el pedido; -1 si no se indicó.</summary>
    public int DestinationNodeId { get; }
    private const int InitialCapacity = 4; 
    public Order(int orderId, Customer customer, int destinationNodeId = -1, int originNodeId = 0)
    {
        OriginNodeId = originNodeId;
        OrderId = orderId;
        DestinationNodeId = destinationNodeId;
        Customer = customer;
        Packages = new Package[InitialCapacity];
        PackageCount = 0;
        Status = OrderStatus.Pending;
        Priority = ShipmentPriority.Standard;
        CreatedAt = DateTime.Now;
    }

    /// <summary>
    /// Cambia el estado validando la transición con <see cref="OrderStatusRules"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Si la transición no es válida.</exception>
    public void ChangeStatus(OrderStatus next)
    {
        if (!OrderStatusRules.IsValidTransition(Status, next))
            throw new InvalidOperationException(
                $"Transición no permitida en el pedido #{OrderId}: de {Status} a {next}.");
        Status = next;
    }

    /// <summary>
    /// Restaura un estado anterior sin validar la transición. De uso exclusivo del Undo/auditoría,
    /// que revierte eventos ya ocurridos (por ejemplo, de Assigned a Pending), y de la salida de un vehículo
    /// cuando devuelve a la cola lo que quedó fuera del camino; el resto del código usa <see cref="ChangeStatus"/>.
    /// </summary>
    internal void RestoreStatus(OrderStatus previous) => Status = previous;

    public void AddPackage(Package package)
    {
        if (PackageCount == Packages.Length)
        {
            Package[] expanded = new Package[Packages.Length * 2];
            for (int i = 0; i < PackageCount; i++)
                expanded[i] = Packages[i];
            Packages = expanded;
        }

        Packages[PackageCount++] = package;

        if (DispatchOrderKey.RankOf(package.Priority) < DispatchOrderKey.RankOf(Priority))
            Priority = package.Priority;
    }

    public double TotalWeightKg()
    {
        double total = 0;
        for (int i = 0; i < PackageCount; i++)
            total += Packages[i].WeightKg;
        return total;
    }
    public override string ToString() =>
        $"Pedido #{OrderId} | Cliente: {Customer.FullName} | " +
        $"Paquetes: {PackageCount} | Estado: {Status} | Prioridad: {Priority}";
}
