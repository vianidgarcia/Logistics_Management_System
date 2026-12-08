using Logistics_Management_System.DataStructures;
using Logistics_Management_System.Domain.Entities;
using static Logistics_Management_System.Tests.TestData;

namespace Logistics_Management_System.Tests.DataStructures;

public class PackageBinarySearchTreeTests
{
    private static PackageBinarySearchTree TreeWith(params string[] trackingNumbers)
    {
        PackageBinarySearchTree tree = new();
        foreach (string tracking in trackingNumbers)
            tree.Insert(Pkg(tracking));
        return tree;
    }

    private static string InOrderKeys(PackageBinarySearchTree tree)
    {
        string keys = "";
        foreach (Package package in tree.GetAllInOrder())
            keys += package.TrackingNumber;
        return keys;
    }

    [Fact]
    public void ArbolVacio_BusquedaDevuelveNullYRecorridoVacio()
    {
        PackageBinarySearchTree tree = new();

        Assert.Equal(0, tree.Count);
        Assert.Null(tree.Search("X"));
        Assert.Empty(tree.GetAllInOrder());
    }

    [Fact]
    public void Insert_PaqueteSeEncuentraPorGuia()
    {
        PackageBinarySearchTree tree = new();
        Package package = Pkg("GUIA-001");
        tree.Insert(package);

        Assert.Same(package, tree.Search("GUIA-001"));
        Assert.Equal(1, tree.Count);
    }

    [Fact]
    public void Search_GuiaInexistente_DevuelveNull()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "T");

        Assert.Null(tree.Search("Z"));
    }

    [Fact]
    public void Search_DistingueMayusculasYMinusculas()
    {
        PackageBinarySearchTree tree = TreeWith("abc");

        Assert.Null(tree.Search("ABC"));
        Assert.NotNull(tree.Search("abc"));
    }

    [Fact]
    public void Insert_GuiaDuplicada_SeIgnoraYNoCambiaConteo()
    {
        PackageBinarySearchTree tree = new();
        Package original = Pkg("GUIA-001");
        tree.Insert(original);
        tree.Insert(Pkg("GUIA-001"));

        Assert.Equal(1, tree.Count);
        Assert.Same(original, tree.Search("GUIA-001"));
    }

    [Fact]
    public void GetAllInOrder_ConDuplicadosIgnorados_NoContieneNulos()
    {
        PackageBinarySearchTree tree = TreeWith("B", "A", "B", "C", "A");

        Package[] packages = tree.GetAllInOrder();

        Assert.Equal(3, packages.Length);
        Assert.Equal("ABC", InOrderKeys(tree));
    }

    [Fact]
    public void GetAllInOrder_DevuelvePaquetesOrdenadosPorGuia()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "T", "A", "E", "R", "Z");

        Assert.Equal("ACEMRTZ", InOrderKeys(tree));
    }

    [Fact]
    public void Delete_GuiaInexistente_DevuelveFalseYNoCambiaConteo()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "T");

        Assert.False(tree.Delete("Z"));
        Assert.Equal(3, tree.Count);
    }

    [Fact]
    public void Delete_ArbolVacio_DevuelveFalse()
    {
        PackageBinarySearchTree tree = new();

        Assert.False(tree.Delete("X"));
        Assert.Equal(0, tree.Count);
    }

    [Fact]
    public void Delete_NodoHoja()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "T");

        Assert.True(tree.Delete("C"));
        Assert.Null(tree.Search("C"));
        Assert.Equal("MT", InOrderKeys(tree));
        Assert.Equal(2, tree.Count);
    }

    [Fact]
    public void Delete_NodoConUnHijo()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "A");

        Assert.True(tree.Delete("C"));
        Assert.NotNull(tree.Search("A"));
        Assert.Equal("AM", InOrderKeys(tree));
    }

    [Fact]
    public void Delete_NodoConDosHijos_UsaSucesorInOrder()
    {
        PackageBinarySearchTree tree = TreeWith("M", "C", "T", "A", "E", "R", "Z");

        Assert.True(tree.Delete("M"));
        Assert.Null(tree.Search("M"));
        Assert.Equal("ACERTZ", InOrderKeys(tree));
        Assert.Equal(6, tree.Count);
    }

    [Fact]
    public void Delete_UnicoNodo_ArbolQuedaVacio()
    {
        PackageBinarySearchTree tree = TreeWith("M");

        Assert.True(tree.Delete("M"));
        Assert.Equal(0, tree.Count);
        Assert.Empty(tree.GetAllInOrder());
    }

    [Fact]
    public void InsercionYaOrdenada_ArbolSeMantieneBalanceado()
    {
        PackageBinarySearchTree tree = new();
        for (int i = 0; i < 1_000; i++)
            tree.Insert(Pkg($"G{i:D4}"));

        Assert.Equal(1_000, tree.Count);
        Assert.NotNull(tree.Search("G0000"));
        Assert.NotNull(tree.Search("G0999"));
        Assert.Equal("G0500", tree.GetAllInOrder()[500].TrackingNumber);
        Assert.True(tree.IsValidAvl());
        Assert.True(tree.Height <= 11); // AVL: ~1.44·log2(1000) = 14.4 como cota; en la práctica 10
    }

    [Theory]
    [InlineData("C", "B", "A")]          // Izquierda-Izquierda  → rotación simple derecha
    [InlineData("A", "B", "C")]          // Derecha-Derecha      → rotación simple izquierda
    [InlineData("C", "A", "B")]          // Izquierda-Derecha    → rotación doble
    [InlineData("A", "C", "B")]          // Derecha-Izquierda    → rotación doble
    public void TresClaves_TodasLasRotaciones_DejanAlturaDos(string a, string b, string c)
    {
        PackageBinarySearchTree tree = TreeWith(a, b, c);

        Assert.Equal(2, tree.Height);
        Assert.True(tree.IsValidAvl());
        Assert.Equal("ABC", InOrderKeys(tree));
    }

    [Fact]
    public void InsercionOrdenada_100k_AlturaLogaritmica()
    {
        PackageBinarySearchTree tree = new();
        for (int i = 0; i < 100_000; i++)
            tree.Insert(Pkg($"TRK-{i:D10}"));

        Assert.Equal(100_000, tree.Count);
        Assert.True(tree.Height <= 17); // ceil(log2(100001)) = 17 en un AVL con inserciones ordenadas
        Assert.True(tree.IsValidAvl());
    }

    [Fact]
    public void EliminacionesIntercaladas_MantienenInvarianteAvl()
    {
        Random random = new(7);
        PackageBinarySearchTree tree = new();
        string[] keys = new string[2_000];
        for (int i = 0; i < keys.Length; i++)
        {
            keys[i] = $"K{i:D5}";
            tree.Insert(Pkg(keys[i]));
        }

        for (int i = keys.Length - 1; i > 0; i--) // baraja Fisher-Yates determinista
        {
            int j = random.Next(i + 1);
            (keys[i], keys[j]) = (keys[j], keys[i]);
        }

        for (int i = 0; i < keys.Length; i += 2)
        {
            Assert.True(tree.Delete(keys[i]));
            if (i % 100 == 0) Assert.True(tree.IsValidAvl());
        }

        Assert.Equal(1_000, tree.Count);
        Assert.True(tree.IsValidAvl());
        Assert.False(tree.Delete(keys[0])); // ya no existe
    }

    [Fact]
    public void InsercionYaOrdenada_25k_NoLanzaStackOverflowYPermiteBuscarEliminarYRecorrer()
    {
        const int count = 25_000;
        PackageBinarySearchTree tree = new();
        for (int i = 0; i < count; i++)
            tree.Insert(Pkg($"TRK-{i:D10}"));

        Assert.Equal(count, tree.Count);
        Assert.NotNull(tree.Search("TRK-0000000000"));
        Assert.NotNull(tree.Search("TRK-0000024999"));
        Assert.True(tree.Delete("TRK-0000012500"));
        Assert.Null(tree.Search("TRK-0000012500"));

        Package[] ordered = tree.GetAllInOrder();
        Assert.Equal(count - 1, ordered.Length);
        Assert.Equal("TRK-0000000000", ordered[0].TrackingNumber);
        Assert.Equal("TRK-0000024999", ordered[^1].TrackingNumber);
    }
}
