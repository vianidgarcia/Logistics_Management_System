using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

public sealed class LogisticsNode
{
    public int NodeId { get; }
    public string Name { get; set; }
    public LogisticsNodeType NodeType { get; set; }

    /// <summary>Código postal del nodo; en un punto de entrega es el del cliente que recibe ahí.</summary>
    public string PostalCode { get; set; }

    public LogisticsNode(int nodeId, string name, LogisticsNodeType nodeType, string postalCode = "")
    {
        NodeId = nodeId;
        Name = name;
        NodeType = nodeType;
        PostalCode = postalCode;
    }
    public override string ToString() => $"[{NodeId}] {Name} ({NodeType})";
}
