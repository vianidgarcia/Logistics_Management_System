using Logistics_Management_System.Domain.Entities;

namespace Logistics_Management_System.Domain.Interfaces;

public interface IPackageIndex
{
    int Count { get; }

    /// <summary>Altura actual del índice (0 si está vacío).</summary>
    int Height { get; }

    /// <summary>Busca una guía y devuelve las claves visitadas desde la raíz.</summary>
    Package? SearchWithTrace(string key, out string[] visited);
    void Insert(Package package);
    Package? Search(string trackingNumber);
    bool Delete(string trackingNumber);
    Package[] GetAllInOrder();
}
