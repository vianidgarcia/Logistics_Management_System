using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.Domain.Entities;

public sealed class Package
{
    public string TrackingNumber { get; }
    public string Description { get; set; }
    public double WeightKg { get; set; }
    public string DestinationPostalCode { get; set; }
    public ShipmentPriority Priority { get; set; }


    public Package(string trackingNumber, string description, double weightKg,
                   string destinationPostalCode, ShipmentPriority priority)
    {
        if (weightKg <= 0)
            throw new ArgumentException("El peso del paquete debe ser mayor a cero.", nameof(weightKg));

        TrackingNumber = trackingNumber;
        Description = description;
        WeightKg = weightKg;
        DestinationPostalCode = destinationPostalCode;
        Priority = priority;
    }
    public override string ToString() =>
        $"{TrackingNumber} | {Description} | {WeightKg:F2} kg | {Priority}";
}
