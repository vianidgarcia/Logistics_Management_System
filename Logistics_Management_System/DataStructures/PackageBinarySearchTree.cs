using Logistics_Management_System.Domain.Entities;
using Logistics_Management_System.Domain.Interfaces;

namespace Logistics_Management_System.DataStructures;

/// <summary>
/// Árbol AVL (ABB auto-balanceado) que indexa <see cref="Package"/> por su
/// <see cref="Package.TrackingNumber"/> (comparación ordinal).
/// Tras cada inserción o eliminación se restablece la condición AVL (la diferencia de
/// alturas de los dos hijos de cualquier nodo es a lo sumo 1) mediante rotaciones
/// simples y dobles, de modo que la altura queda acotada por ~1.44·log2(n) y
/// Insert / Search / Delete son O(log n) en el PEOR caso, incluso con guías consecutivas.
/// NO usa System.Collections.Generic.
/// </summary>
public sealed class PackageBinarySearchTree : IPackageIndex
{
    private sealed class AvlNode
    {
        public Package  Package;
        public AvlNode? Left;
        public AvlNode? Right;
        public int      Height;

        public AvlNode(Package package)
        {
            Package = package;
            Left    = null;
            Right   = null;
            Height  = 1;
        }
    }

    private AvlNode? _root;
    private int      _count;

    /// <inheritdoc/>
    public int Count => _count;

    /// <summary>
    /// Comparaciones de número de guía hechas por <see cref="Search"/> desde el último
    /// <see cref="ResetSearchComparisons"/>. Crece como O(log n) por búsqueda.
    /// </summary>
    public long SearchComparisons { get; private set; }

    /// <summary>Reinicia el contador de comparaciones de búsqueda. Complejidad: O(1).</summary>
    public void ResetSearchComparisons() => SearchComparisons = 0;

    /// <summary>Altura del árbol (0 si está vacío). Con el balanceo AVL es O(log n).</summary>
    public int Height => HeightOf(_root);

    // ── Utilidades de balanceo ───────────────────────────────────────────────

    private static int HeightOf(AvlNode? node) => node?.Height ?? 0;

    private static void UpdateHeight(AvlNode node) =>
        node.Height = 1 + Math.Max(HeightOf(node.Left), HeightOf(node.Right));

    private static int BalanceFactor(AvlNode node) => HeightOf(node.Left) - HeightOf(node.Right);

    /// <summary>Rotación simple a la derecha (caso Izquierda-Izquierda). O(1).</summary>
    private static AvlNode RotateRight(AvlNode y)
    {
        AvlNode x = y.Left!;
        y.Left  = x.Right;
        x.Right = y;
        UpdateHeight(y);
        UpdateHeight(x);
        return x;
    }

    /// <summary>Rotación simple a la izquierda (caso Derecha-Derecha). O(1).</summary>
    private static AvlNode RotateLeft(AvlNode x)
    {
        AvlNode y = x.Right!;
        x.Right = y.Left;
        y.Left  = x;
        UpdateHeight(x);
        UpdateHeight(y);
        return y;
    }

    /// <summary>
    /// Actualiza la altura de <paramref name="node"/> y, si está desbalanceado (|FB| &gt; 1),
    /// aplica la rotación simple o doble que corresponda. Devuelve la nueva raíz del subárbol.
    /// </summary>
    private static AvlNode Rebalance(AvlNode node)
    {
        UpdateHeight(node);
        int balance = BalanceFactor(node);

        if (balance > 1)                                   // pesado a la izquierda
        {
            if (BalanceFactor(node.Left!) < 0)             // Izquierda-Derecha: rotación doble
                node.Left = RotateLeft(node.Left!);
            return RotateRight(node);
        }

        if (balance < -1)                                  // pesado a la derecha
        {
            if (BalanceFactor(node.Right!) > 0)            // Derecha-Izquierda: rotación doble
                node.Right = RotateRight(node.Right!);
            return RotateLeft(node);
        }

        return node;
    }

    // ── Operaciones ──────────────────────────────────────────────────────────

    /// <inheritdoc/>
    /// <remarks>
    /// Complejidad: O(log n) en el peor caso (la recursión llega como mucho a ~1.44·log2 n niveles,
    /// por lo que no hay riesgo de desbordar la pila). Las guías duplicadas se ignoran y no
    /// modifican <see cref="Count"/>.
    /// </remarks>
    public void Insert(Package package) => _root = Insert(_root, package);

    private AvlNode Insert(AvlNode? node, Package package)
    {
        if (node is null)
        {
            _count++;
            return new AvlNode(package);
        }

        int cmp = string.Compare(package.TrackingNumber, node.Package.TrackingNumber,
                                 StringComparison.Ordinal);

        if      (cmp < 0) node.Left  = Insert(node.Left,  package);
        else if (cmp > 0) node.Right = Insert(node.Right, package);
        else              return node; // Duplicado: se ignora para mantener unicidad de guía

        return Rebalance(node);
    }

    /// <inheritdoc/>
    /// <remarks>Complejidad: O(log n) en el peor caso. Implementación iterativa.</remarks>
    public Package? Search(string trackingNumber)
    {
        AvlNode? current = _root;
        while (current is not null)
        {
            SearchComparisons++;
            int cmp = string.Compare(trackingNumber,
                                     current.Package.TrackingNumber,
                                     StringComparison.Ordinal);

            if      (cmp < 0) current = current.Left;
            else if (cmp > 0) current = current.Right;
            else              return current.Package;
        }
        return null;
    }

    /// <summary>
    /// Busca una guía registrando las claves que se visitan desde la raíz, para mostrar cuántas comparaciones
    /// cuesta. No modifica <see cref="SearchComparisons"/>.
    /// </summary>
    /// <param name="key">Número de guía a buscar.</param>
    /// <param name="visited">Claves visitadas en orden, de la raíz al nodo donde terminó la búsqueda;
    /// su longitud es el número de comparaciones (siempre ≤ la altura del árbol).</param>
    /// <returns>El paquete encontrado, o <c>null</c>.</returns>
    /// <remarks>Complejidad: O(log n) en el peor caso, iterativa.</remarks>
    public Package? SearchWithTrace(string key, out string[] visited)
    {
        string[] path = new string[HeightOf(_root)];
        int length = 0;

        AvlNode? current = _root;
        Package? found = null;
        while (current is not null)
        {
            path[length++] = current.Package.TrackingNumber;
            int cmp = string.Compare(key, current.Package.TrackingNumber, StringComparison.Ordinal);

            if      (cmp < 0) current = current.Left;
            else if (cmp > 0) current = current.Right;
            else { found = current.Package; break; }
        }

        visited = new string[length];
        for (int i = 0; i < length; i++)
        {
            visited[i] = path[i];
            path[i] = null!;   // Nulificar referencia huérfana
        }
        return found;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Eliminación en los tres casos clásicos (hoja, un hijo, dos hijos con sucesor In-Order),
    /// rebalanceando cada nodo del camino de regreso. Complejidad: O(log n) en el peor caso.
    /// </remarks>
    public bool Delete(string trackingNumber)
    {
        bool removed = false;
        _root = Delete(_root, trackingNumber, ref removed);
        if (removed) _count--;
        return removed;
    }

    private static AvlNode? Delete(AvlNode? node, string trackingNumber, ref bool removed)
    {
        if (node is null)
            return null;

        int cmp = string.Compare(trackingNumber, node.Package.TrackingNumber,
                                 StringComparison.Ordinal);

        if (cmp < 0)
        {
            node.Left = Delete(node.Left, trackingNumber, ref removed);
        }
        else if (cmp > 0)
        {
            node.Right = Delete(node.Right, trackingNumber, ref removed);
        }
        else
        {
            removed = true;

            // Casos 1 y 2: hoja o un solo hijo → el hijo (o null) ocupa su lugar
            if (node.Left is null || node.Right is null)
            {
                AvlNode? child = node.Left ?? node.Right;
                node.Left  = null;
                node.Right = null;
                return child;
            }

            // Caso 3: dos hijos → se copia el sucesor In-Order y se elimina de la derecha
            AvlNode successor = node.Right;
            while (successor.Left is not null)
                successor = successor.Left;

            node.Package = successor.Package;
            bool ignored = false;
            node.Right = Delete(node.Right, successor.Package.TrackingNumber, ref ignored);
        }

        return Rebalance(node);
    }

    /// <summary>
    /// Verifica que el árbol cumple la condición AVL, el orden de las claves y que las alturas
    /// almacenadas son correctas. Pensado para pruebas y depuración. O(n).
    /// </summary>
    public bool IsValidAvl() => Validate(_root, null, null) >= 0;

    private static int Validate(AvlNode? node, string? min, string? max)
    {
        if (node is null) return 0;

        string key = node.Package.TrackingNumber;
        if (min is not null && string.CompareOrdinal(key, min) <= 0) return -1;
        if (max is not null && string.CompareOrdinal(key, max) >= 0) return -1;

        int left  = Validate(node.Left,  min, key);
        int right = Validate(node.Right, key, max);
        if (left < 0 || right < 0)            return -1;
        if (Math.Abs(left - right) > 1)       return -1;

        int height = 1 + Math.Max(left, right);
        return node.Height == height ? height : -1;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Recorrido In-Order iterativo (Izquierda → Raíz → Derecha) usando pila propia.
    /// Complejidad: O(n).
    /// </remarks>
    public Package[] GetAllInOrder()
    {
        Package[] result = new Package[_count];
        if (_root is null)
            return result;

        LinkedAuditStack<AvlNode> stack   = new();
        AvlNode?                  current = _root;
        int                       index   = 0;

        while (current is not null || !stack.IsEmpty)
        {
            while (current is not null)
            {
                stack.Push(current);
                current = current.Left;
            }

            current = stack.Pop();
            result[index++] = current.Package;
            current = current.Right;
        }

        return result;
    }
}