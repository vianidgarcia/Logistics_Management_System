using Logistics_Management_System.DataStructures;
   
namespace Logistics_Management_System.Tests.DataStructures;

public class MinHeapPriorityQueueTests
{
    [Fact]
    public void NuevaCola_EstaVacia()
    {
        MinHeapPriorityQueue<string> queue = new();

        Assert.True(queue.IsEmpty);
        Assert.Equal(0, queue.Count);
    }

    [Fact]
    public void Dequeue_ColaVacia_LanzaInvalidOperationException()
    {
        MinHeapPriorityQueue<string> queue = new();

        Assert.Throws<InvalidOperationException>(() => queue.Dequeue());
    }

    [Fact]
    public void Peek_ColaVacia_LanzaInvalidOperationException()
    {
        MinHeapPriorityQueue<string> queue = new();

        Assert.Throws<InvalidOperationException>(() => queue.Peek());
    }

    [Fact]
    public void Dequeue_DevuelveElementosDeMenorAMayorPrioridad()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("cinco", 5);
        queue.Enqueue("uno",   1);
        queue.Enqueue("tres",  3);
        queue.Enqueue("dos",   2);
        queue.Enqueue("cuatro", 4);

        Assert.Equal("uno",    queue.Dequeue());
        Assert.Equal("dos",    queue.Dequeue());
        Assert.Equal("tres",   queue.Dequeue());
        Assert.Equal("cuatro", queue.Dequeue());
        Assert.Equal("cinco",  queue.Dequeue());
        Assert.True(queue.IsEmpty);
    }

    [Fact]
    public void Peek_NoRemueveElemento()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("A", 2);
        queue.Enqueue("B", 1);

        Assert.Equal("B", queue.Peek());
        Assert.Equal(2, queue.Count);
    }

    [Fact]
    public void CapacidadInicialMinima_CreceAutomaticamente()
    {
        MinHeapPriorityQueue<int> queue = new(1);
        for (int i = 100; i > 0; i--)
            queue.Enqueue(i, i);

        Assert.Equal(100, queue.Count);
        for (int expected = 1; expected <= 100; expected++)
            Assert.Equal(expected, queue.Dequeue());
    }

    [Fact]
    public void PrioridadesIguales_DevuelveTodosLosElementos()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("A", 1);
        queue.Enqueue("B", 1);
        queue.Enqueue("C", 1);

        string result = queue.Dequeue() + queue.Dequeue() + queue.Dequeue();

        Assert.Contains("A", result);
        Assert.Contains("B", result);
        Assert.Contains("C", result);
        Assert.True(queue.IsEmpty);
    }

    [Fact]
    public void PrioridadesNegativasYDecimales_SeOrdenanCorrectamente()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("cero",     0);
        queue.Enqueue("decimal",  2.25);
        queue.Enqueue("negativo", -1.5);

        Assert.Equal("negativo", queue.Dequeue());
        Assert.Equal("cero",     queue.Dequeue());
        Assert.Equal("decimal",  queue.Dequeue());
    }

    [Fact]
    public void EnqueueYDequeueIntercalados_MantienenElMinimo()
    {
        MinHeapPriorityQueue<int> queue = new();
        queue.Enqueue(10, 10);
        queue.Enqueue(5, 5);
        Assert.Equal(5, queue.Dequeue());

        queue.Enqueue(1, 1);
        queue.Enqueue(7, 7);
        Assert.Equal(1, queue.Dequeue());
        Assert.Equal(7, queue.Dequeue());
        Assert.Equal(10, queue.Dequeue());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_CapacidadInicialMenorAUno_LanzaArgumentOutOfRangeException(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new MinHeapPriorityQueue<int>(capacity));
    }

    // ── Estabilidad (FIFO en empates) ────────────────────────────────────────

    [Fact]
    public void MismaPrioridad_SaleEnOrdenFifo()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("E1", 1);
        queue.Enqueue("E2", 1);
        queue.Enqueue("E3", 1);

        Assert.Equal("E1", queue.Dequeue());
        Assert.Equal("E2", queue.Dequeue());   // antes del arreglo salía E3
        Assert.Equal("E3", queue.Dequeue());
    }

    [Fact]
    public void MezclaDePrioridadesConEmpates_RespetaPrioridadYLuegoLlegada()
    {
        MinHeapPriorityQueue<string> queue = new();
        string[] input = { "S1", "E1", "S2", "E2", "S3", "E3", "E4", "S4" };
        foreach (string s in input)
            queue.Enqueue(s, s[0] == 'E' ? 1 : 2);

        string[] expected = { "E1", "E2", "E3", "E4", "S1", "S2", "S3", "S4" };
        foreach (string e in expected)
            Assert.Equal(e, queue.Dequeue());
    }

    [Fact]
    public void ElementoReencoladoConSuSecuenciaOriginal_SaleAntesQueLosPosteriores()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("A", 2, sequence: 1);
        queue.Enqueue("B", 2, sequence: 2);
        queue.Enqueue("C", 2, sequence: 3);

        string a = queue.Dequeue();            // sale A
        queue.Enqueue("D", 2, sequence: 4);
        queue.Enqueue(a, 2, sequence: 1);      // A regresa con su lugar original

        Assert.Equal("A", queue.Dequeue());
        Assert.Equal("B", queue.Dequeue());
        Assert.Equal("C", queue.Dequeue());
        Assert.Equal("D", queue.Dequeue());
    }

    [Fact]
    public void EnqueueSinSecuencia_ContinuaDespuesDeLasSecuenciasExplicitas()
    {
        MinHeapPriorityQueue<string> queue = new();
        queue.Enqueue("explicito", 1, sequence: 50);
        queue.Enqueue("automatico", 1);

        Assert.Equal("explicito", queue.Dequeue());
        Assert.Equal("automatico", queue.Dequeue());
    }
}
