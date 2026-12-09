using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

public sealed class LogisticsNode
{
    public int NodeId { get; }
    public string Name { get; set; }
    public LogisticsNodeType NodeType { get; set; }

    /// <summary>Código postal del nodo; en un punto de entrega es el del cliente que recibe ahí.</summary>
    public string PostalCode { get; set; }

    /// <summary>Posición horizontal en el mapa, de 0 (izquierda) a 1 (derecha).</summary>
    public double MapX { get; set; }

    /// <summary>Posición vertical en el mapa, de 0 (arriba) a 1 (abajo).</summary>
    public double MapY { get; set; }

    public LogisticsNode(int nodeId, string name, LogisticsNodeType nodeType, string postalCode = "",
                         double mapX = 0, double mapY = 0)
    {
        NodeId = nodeId;
        Name = name;
        NodeType = nodeType;
        PostalCode = postalCode;
        MapX = mapX;
        MapY = mapY;
    }
    public override string ToString() => $"[{NodeId}] {Name} ({NodeType})";
}
