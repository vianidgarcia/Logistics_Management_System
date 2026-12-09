using Logistics_Management_System.Benchmarks;
using Logistics_Management_System.UI.Controls;
using static Logistics_Management_System.Benchmarks.PerformanceBenchmarkRunner;

namespace Logistics_Management_System.UI;

// Página 3: medición de rendimiento (ordenamiento y búsqueda) con tabla y gráficas comparativas.
public sealed partial class MainForm
{
    private Button         _btnRunBenchmark = null!;
    private Label          _lblBenchStatus  = null!;
    private LinkLabel      _lnkCsv          = null!;
    private ProgressBar    _progress        = null!;
    private Label          _lblBenchEmpty   = null!;
    private DataGridView   _dgvBenchmarks   = null!;
    private BenchmarkChart _chartSort       = null!;
    private BenchmarkChart _chartSearch     = null!;
    private BenchmarkChart _chartComparisons = null!;
    private BenchmarkChart _chartBytes      = null!;
    private BenchmarkChart _chartCriteria   = null!;
    private Button         _btnViewTable    = null!;
    private Button         _btnViewCharts   = null!;
    private Control        _tableView       = null!;
    private Control        _chartsView      = null!;
    private string?        _lastCsvPath;

    private Control BuildBenchmarkPage()
    {
        Panel page = new();
        TableLayoutPanel body = NewPageBody(new RowStyle(SizeType.Absolute, UiMetrics.BenchmarkRunRowHeight), new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(NewPageHeader("Rendimiento", "Mida cuánto tardan los algoritmos con volúmenes grandes de datos."), 0, 0);
        body.Controls.Add(BuildBenchmarkRunCard(), 0, 1);
        body.Controls.Add(BuildBenchmarkResultsCard(), 0, 2);
        page.Controls.Add(body);
        return page;
    }

    /// <summary>Controles compactos en una sola fila: ejecutar, estado y enlace al CSV.</summary>
    private Control BuildBenchmarkRunCard()
    {
        Card run = new() { Dock = DockStyle.Fill, Padding = new Padding(18, 10, 18, 10) };
        TableLayoutPanel t = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.BenchmarkRunColumnWidth));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _btnRunBenchmark = NewButton("Ejecutar pruebas", ButtonKind.Primary, UiMetrics.RunButtonWidth, UiMetrics.RunButtonHeight);
        _btnRunBenchmark.Margin = Padding.Empty;
        _btnRunBenchmark.Anchor = AnchorStyles.Left;
        _btnRunBenchmark.Click += BtnRunBenchmark_Click;
        t.Controls.Add(_btnRunBenchmark, 0, 0);

        TableLayoutPanel status = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        status.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        status.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        status.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.ProgressHeight));
        _lblBenchStatus = new Label
        {
            Text = $"Listo para ejecutar: con {SizesText()} paquetes mide QuickSort (peso, código postal y prioridad), la cola de prioridad, " +
                   "el árbol AVL contra la búsqueda secuencial, las comparaciones y la memoria asignada.",
            ForeColor = Theme.Muted, Font = Theme.Body, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        };
        _progress = new ProgressBar
        {
            Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Visible = false, Dock = DockStyle.Fill, Margin = Padding.Empty
        };
        status.Controls.Add(_lblBenchStatus, 0, 0);
        status.Controls.Add(_progress, 0, 1);
        t.Controls.Add(status, 1, 0);

        _lnkCsv = new LinkLabel
        {
            Text = "Mostrar el archivo CSV", Visible = false, AutoSize = true, Anchor = AnchorStyles.Right,
            LinkColor = Theme.Primary, ActiveLinkColor = Theme.PrimaryHover, VisitedLinkColor = Theme.Primary
        };
        _lnkCsv.LinkClicked += (_, _) =>
        {
            if (_lastCsvPath is not null && File.Exists(_lastCsvPath))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_lastCsvPath}\"") { UseShellExecute = true });
        };
        t.Controls.Add(_lnkCsv, 2, 0);
        run.Controls.Add(t);
        return run;
    }

    private Control BuildBenchmarkResultsCard()
    {
        Card results = new() { Dock = DockStyle.Fill, Margin = Padding.Empty };
        TableLayoutPanel rt = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
        rt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rt.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.ResultsHeaderHeight));
        rt.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        // Encabezado: título y selector de vista
        TableLayoutPanel head = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1, Margin = Padding.Empty };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.TableToggleWidth));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, UiMetrics.ChartsToggleWidth));
        head.Controls.Add(NewCardTitle("Resultados"), 0, 0);
        _btnViewCharts = NewButton("Gráficas", ButtonKind.Outline, UiMetrics.ChartsToggleWidth, UiMetrics.ToggleHeight);
        _btnViewTable  = NewButton("Tabla", ButtonKind.Outline, UiMetrics.TableToggleWidth, UiMetrics.ToggleHeight);
        foreach (Button b in new[] { _btnViewTable, _btnViewCharts })
        {
            b.Margin = Padding.Empty;
            b.Anchor = AnchorStyles.Left;
        }
        _btnViewTable.Click  += (_, _) => SetResultsView(charts: false);
        _btnViewCharts.Click += (_, _) => SetResultsView(charts: true);
        head.Controls.Add(_btnViewTable, 1, 0);
        head.Controls.Add(_btnViewCharts, 2, 0);
        rt.Controls.Add(head, 0, 0);

        // Vista de tabla
        _dgvBenchmarks = new DataGridView { Dock = DockStyle.Fill };
        StyleGrid(_dgvBenchmarks);
        _dgvBenchmarks.Columns.Add(Column("ColTest",       "Prueba", UiMetrics.BenchTestColumnWeight));
        _dgvBenchmarks.Columns.Add(Column("ColRecords",    "Registros", UiMetrics.BenchRecordsColumnWeight, right: true));
        _dgvBenchmarks.Columns.Add(Column("ColComparisons", "Comparaciones", UiMetrics.BenchMetricColumnWeight, right: true));
        _dgvBenchmarks.Columns.Add(Column("ColBytes",      "Bytes asignados", UiMetrics.BenchMetricColumnWeight, right: true));
        _dgvBenchmarks.Columns.Add(Column("ColWall",       "Tiempo real (ms)", UiMetrics.BenchMetricColumnWeight, right: true));
        _dgvBenchmarks.Columns.Add(Column("ColCpu",        "Tiempo de CPU (ms)", UiMetrics.BenchMetricColumnWeight, right: true));
        _dgvBenchmarks.Columns.Add(Column("ColThroughput", "Registros por ms", UiMetrics.BenchMetricColumnWeight, right: true));
        _lblBenchEmpty = AttachEmptyState(_dgvBenchmarks, "Sin resultados todavía.\r\nPresione Ejecutar pruebas para generarlos.");
        _tableView = _dgvBenchmarks;

        // Vista de gráficas: ordenamiento y búsqueda lado a lado
        // Cinco gráficas en una cuadrícula de 6 columnas × 2 filas que ocupa todo el espacio:
        // arriba tres de 2 columnas y abajo dos de 3. Si la ventana es muy pequeña, el panel se desplaza.
        TableLayoutPanel charts = new() { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 2, Margin = Padding.Empty };
        for (int c = 0; c < 6; c++) charts.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        charts.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        _chartSort = new BenchmarkChart
        {
            Dock = DockStyle.Fill, Margin = new Padding(0, 4, 10, 8),
            ChartTitle = "QuickSort por peso",
            Subtitle = "Tiempo en ms; curva teórica n·log₂n ajustada.",
            Footnote = $"Escala lineal. Mediana de {_config.Benchmark.Repetitions} mediciones."
        };
        _chartSearch = new BenchmarkChart
        {
            Dock = DockStyle.Fill, Margin = new Padding(10, 4, 0, 8),
            ChartTitle = "Búsqueda: AVL vs. secuencial",
            Subtitle = $"Tiempo en ms para recuperar {_config.Benchmark.SearchKeysPerSize} guías.",
            Footnote = "Escala logarítmica (cada marca vale 10 veces la anterior).",
            LogScale = true
        };
        _chartComparisons = new BenchmarkChart
        {
            Dock = DockStyle.Fill, Margin = new Padding(0, 4, 10, 8),
            ChartTitle = "Comparaciones vs. teoría",
            Subtitle = "QuickSort ~ n·log₂n, AVL ~ log₂n, secuencial ~ n.",
            Footnote = $"Escala logarítmica; búsquedas: total de {_config.Benchmark.SearchKeysPerSize} guías.",
            YUnit = "comparaciones", LogScale = true
        };
        _chartBytes = new BenchmarkChart
        {
            Dock = DockStyle.Fill, Margin = new Padding(10, 4, 0, 8),
            ChartTitle = "Memoria asignada",
            Subtitle = "Bytes asignados en el montículo, en KB.",
            Footnote = "Escala lineal. Solo el AVL asigna (un nodo por paquete).",
            YUnit = "KB"
        };
        _chartCriteria = new BenchmarkChart
        {
            Dock = DockStyle.Fill, Margin = new Padding(0, 4, 10, 8),
            ChartTitle = "QuickSort por criterio",
            Subtitle = "Tiempo real en ms: peso, código postal y prioridad.",
            Footnote = "Escala lineal. La prioridad (2 valores) se ordena más rápido."
        };
        // Margen horizontal uniforme entre las gráficas de una misma fila
        _chartSearch.Margin = _chartComparisons.Margin = _chartCriteria.Margin = new Padding(10, 4, 10, 8);
        _chartSort.Margin = new Padding(0, 4, 10, 8);
        _chartComparisons.Margin = new Padding(10, 4, 0, 8);
        _chartBytes.Margin = new Padding(0, 4, 10, 8);
        _chartCriteria.Margin = new Padding(10, 4, 0, 8);
        charts.Controls.Add(_chartSort, 0, 0);
        charts.SetColumnSpan(_chartSort, 2);
        charts.Controls.Add(_chartSearch, 2, 0);
        charts.SetColumnSpan(_chartSearch, 2);
        charts.Controls.Add(_chartComparisons, 4, 0);
        charts.SetColumnSpan(_chartComparisons, 2);
        charts.Controls.Add(_chartBytes, 0, 1);
        charts.SetColumnSpan(_chartBytes, 3);
        charts.Controls.Add(_chartCriteria, 3, 1);
        charts.SetColumnSpan(_chartCriteria, 3);
        Panel chartsScroll = new() { Dock = DockStyle.Fill, AutoScroll = true, AutoScrollMinSize = new Size(UiMetrics.ChartsMinWidth, UiMetrics.ChartsMinHeight) };
        chartsScroll.Controls.Add(charts);
        _chartsView = chartsScroll;

        Panel host = new() { Dock = DockStyle.Fill };
        host.Controls.Add(_chartsView);
        host.Controls.Add(_tableView);
        rt.Controls.Add(host, 0, 1);

        results.Controls.Add(rt);
        return results;
    }

    /// <summary>Tamaños del banco de pruebas en texto: «a, b y c».</summary>
    private string SizesText()
    {
        int[] sizes = _config.Benchmark.Sizes;
        string text = Count(sizes[0]);
        for (int i = 1; i < sizes.Length; i++)
            text += (i == sizes.Length - 1 ? " y " : ", ") + Count(sizes[i]);
        return text;
    }

    /// <summary>
    /// Alterna entre la tabla y las gráficas; la vista activa se ve en tono oscuro.
    /// Se cambia el orden de apilado en lugar de Visible: así ambas vistas conservan su
    /// ventana y tamaño reales (ocultar la gráfica antes de mostrar el formulario la dejaba sin tamaño nativo).
    /// </summary>
    private void SetResultsView(bool charts)
    {
        (charts ? _chartsView : _tableView).BringToFront();
        _dgvBenchmarks.TabStop = !charts;
        StyleToggle(_btnViewCharts, charts);
        StyleToggle(_btnViewTable, !charts);
    }

    private static void StyleToggle(Button b, bool active)
    {
        b.BackColor = active ? Theme.Rail : Theme.Card;
        b.ForeColor = active ? Color.White : Theme.Ink;
        b.FlatAppearance.MouseOverBackColor = active ? Theme.RailHover : Theme.ButtonHover;
        b.FlatAppearance.MouseDownBackColor = b.FlatAppearance.MouseOverBackColor;
        b.AccessibleDescription = active ? "Vista activa" : string.Empty;
    }

    private async void BtnRunBenchmark_Click(object? sender, EventArgs e)
    {
        _btnRunBenchmark.Enabled = false;
        _lnkCsv.Visible          = false;
        _progress.Visible        = true;
        _lblBenchStatus.Text      = "Ejecutando pruebas. Puede tardar unos segundos.";
        _lblBenchStatus.ForeColor = Theme.Warn;
        ShowStatus("Ejecutando pruebas de rendimiento…", Tone.Info);

        try
        {
            BenchmarkResult[] all = await Task.Run(() =>
            {
                PerformanceBenchmarkRunner runner = new(_config);
                return Concat(Concat(runner.RunAll(), runner.RunSearchComparison()), runner.RunPriorityQueue());
            });
            FillBenchmarkGrid(all);
            FillBenchmarkCharts(all);
            SetResultsView(charts: true);

            CsvBenchmarkExporter exporter = new();
            string fileName  = exporter.GenerateFileName();
            string outputDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (string.IsNullOrWhiteSpace(outputDir) || !Directory.Exists(outputDir))
                outputDir = AppContext.BaseDirectory;
            _lastCsvPath = Path.Combine(outputDir, fileName);
            exporter.Export(all, _lastCsvPath);

            _lblBenchStatus.Text      = $"Listo. Se guardó {fileName}";
            _lblBenchStatus.ForeColor = Theme.Success;
            _lnkCsv.Visible           = true;
            ShowStatus("Pruebas completadas y resultados exportados a CSV.", Tone.Success);
        }
        catch (Exception ex)
        {
            _lblBenchStatus.Text      = $"No se pudieron ejecutar las pruebas: {ex.Message}";
            _lblBenchStatus.ForeColor = Theme.Danger;
            ShowStatus("Las pruebas de rendimiento fallaron.", Tone.Error);
        }
        finally
        {
            _progress.Visible        = false;
            _btnRunBenchmark.Enabled = true;
        }
    }

    private static BenchmarkResult[] Concat(BenchmarkResult[] a, BenchmarkResult[] b)
    {
        BenchmarkResult[] all = new BenchmarkResult[a.Length + b.Length];
        for (int i = 0; i < a.Length; i++) all[i] = a[i];
        for (int i = 0; i < b.Length; i++) all[a.Length + i] = b[i];
        return all;
    }

    private void FillBenchmarkGrid(BenchmarkResult[] results)
    {
        _dgvBenchmarks.SuspendLayout();
        try
        {
            _dgvBenchmarks.Rows.Clear();
            foreach (BenchmarkResult r in results)
            {
                double throughput = r.RecordCount / (r.WallClockMs > 0 ? r.WallClockMs : 1);
                _dgvBenchmarks.Rows.Add(r.TestName, $"{r.RecordCount:N0}",
                                        r.Comparisons is long c ? $"{c:N0}" : "—", $"{r.AllocatedBytes:N0}",
                                        $"{r.WallClockMs:F2}", $"{r.CpuTimeMs:F2}", $"{throughput:F0}");
            }
            _lblBenchEmpty.Visible = results.Length == 0;
        }
        finally
        {
            _dgvBenchmarks.ResumeLayout();
        }
    }

    // ── Gráficas ─────────────────────────────────────────────────────────────

    private void FillBenchmarkCharts(BenchmarkResult[] results)
    {
        double[] sizes = SizesOf(results, QuickSortTestName);
        if (sizes.Length == 0) return;

        double[] sortWall = ValuesOf(results, QuickSortTestName, cpu: false);
        double[] sortCpu  = ValuesOf(results, QuickSortTestName, cpu: true);
        _chartSort.SetData(sizes, new[]
        {
            new ChartSeries { Name = "Tiempo real",  Color = Theme.Primary, Values = sortWall, Marker = 0 },
            new ChartSeries { Name = "Tiempo de CPU", Color = Theme.SeriesAmber, Values = sortCpu, Marker = 1 },
            new ChartSeries
            {
                Name = "O(n log n)", Color = Theme.Muted, Dashed = true, Marker = -1,
                Values = FitTheory(sizes, sortWall, n => n * Math.Log2(n))
            }
        });

        double[] abb = ValuesOf(results, AbbSearchTestName, cpu: false);
        double[] seq = ValuesOf(results, SequentialSearchTestName, cpu: false);
        if (abb.Length == sizes.Length && seq.Length == sizes.Length)
        {
            _chartSearch.SetData(sizes, new[]
            {
                new ChartSeries { Name = "ABB", Color = Theme.Primary, Values = abb, Marker = 0 },
                new ChartSeries { Name = "Secuencial", Color = Theme.SeriesAmber, Values = seq, Marker = 1 },
                new ChartSeries
                {
                    Name = "O(log n)", Color = Theme.Primary, Dashed = true, Marker = -1,
                    Values = FitTheory(sizes, abb, n => Math.Log2(n))
                },
                new ChartSeries
                {
                    Name = "O(n)", Color = Theme.SeriesAmber, Dashed = true, Marker = -1,
                    Values = FitTheory(sizes, seq, n => n)
                }
            });
        }

        FillComparisonChart(results, sizes);
        FillBytesChart(results, sizes);
        FillCriteriaChart(results, sizes);
    }

    /// <summary>Comparaciones medidas de QuickSort, AVL y secuencial contra n·log₂n, log₂n y n.</summary>
    private void FillComparisonChart(BenchmarkResult[] results, double[] sizes)
    {
        double[] qs  = ValuesOf(results, QuickSortTestName, Metric.Comparisons);
        double[] abb = ValuesOf(results, AbbSearchTestName, Metric.Comparisons);
        double[] seq = ValuesOf(results, SequentialSearchTestName, Metric.Comparisons);
        if (qs.Length != sizes.Length || abb.Length != sizes.Length || seq.Length != sizes.Length) return;

        Color amber = Theme.SeriesAmber;
        Color teal  = Theme.SeriesTeal;
        _chartComparisons.SetData(sizes, new[]
        {
            new ChartSeries { Name = "QuickSort", Color = Theme.Primary, Values = qs, Marker = 0 },
            new ChartSeries { Name = "Búsqueda AVL", Color = teal, Values = abb, Marker = 1 },
            new ChartSeries { Name = "Búsqueda secuencial", Color = amber, Values = seq, Marker = 2 },
            new ChartSeries { Name = "n·log₂n", Color = Theme.Primary, Dashed = true, Marker = -1,
                              Values = FitTheory(sizes, qs, n => n * Math.Log2(n)) },
            new ChartSeries { Name = "log₂n", Color = teal, Dashed = true, Marker = -1,
                              Values = FitTheory(sizes, abb, n => Math.Log2(n)) },
            new ChartSeries { Name = "n", Color = amber, Dashed = true, Marker = -1,
                              Values = FitTheory(sizes, seq, n => n) }
        });
    }

    /// <summary>Bytes asignados (en KB) por cada prueba de ordenamiento, inserción y búsqueda.</summary>
    private void FillBytesChart(BenchmarkResult[] results, double[] sizes)
    {
        double[] qs  = ToKilobytes(ValuesOf(results, QuickSortTestName, Metric.Bytes));
        double[] ins = ToKilobytes(ValuesOf(results, AbbInsertSearchTestName, Metric.Bytes));
        double[] abb = ToKilobytes(ValuesOf(results, AbbSearchTestName, Metric.Bytes));
        double[] seq = ToKilobytes(ValuesOf(results, SequentialSearchTestName, Metric.Bytes));
        if (qs.Length != sizes.Length || ins.Length != sizes.Length ||
            abb.Length != sizes.Length || seq.Length != sizes.Length) return;

        _chartBytes.SetData(sizes, new[]
        {
            new ChartSeries { Name = "AVL: insertar + buscar", Color = Theme.Primary, Values = ins, Marker = 0 },
            new ChartSeries { Name = "QuickSort", Color = Theme.SeriesAmber, Values = qs, Marker = 1 },
            new ChartSeries { Name = "Búsqueda AVL", Color = Theme.SeriesTeal, Values = abb, Marker = 2 },
            new ChartSeries { Name = "Búsqueda secuencial", Color = Theme.Muted, Values = seq, Marker = 3 }
        });
    }

    /// <summary>Tiempo real de QuickSort por peso, código postal y prioridad en cada tamaño.</summary>
    private void FillCriteriaChart(BenchmarkResult[] results, double[] sizes)
    {
        double[] weight   = ValuesOf(results, QuickSortTestName, Metric.Wall);
        double[] postal   = ValuesOf(results, QuickSortPostalTestName, Metric.Wall);
        double[] priority = ValuesOf(results, QuickSortPriorityTestName, Metric.Wall);
        if (weight.Length != sizes.Length || postal.Length != sizes.Length || priority.Length != sizes.Length) return;

        _chartCriteria.SetData(sizes, new[]
        {
            new ChartSeries { Name = "Peso", Color = Theme.Primary, Values = weight, Marker = 0 },
            new ChartSeries { Name = "Código postal", Color = Theme.SeriesAmber, Values = postal, Marker = 1 },
            new ChartSeries { Name = "Prioridad", Color = Theme.SeriesTeal, Values = priority, Marker = 2 }
        });
    }

    private static double[] ToKilobytes(double[] bytes)
    {
        double[] kb = new double[bytes.Length];
        for (int i = 0; i < bytes.Length; i++) kb[i] = bytes[i] / 1024.0;
        return kb;
    }

    /// <summary>Tamaños (registros) de las pruebas cuyo nombre empieza con <paramref name="name"/>, en orden de aparición.</summary>
    private static double[] SizesOf(BenchmarkResult[] results, string name)
    {
        int count = 0;
        foreach (BenchmarkResult r in results)
            if (r.TestName.StartsWith(name, StringComparison.Ordinal)) count++;

        double[] sizes = new double[count];
        int i = 0;
        foreach (BenchmarkResult r in results)
            if (r.TestName.StartsWith(name, StringComparison.Ordinal)) sizes[i++] = r.RecordCount;
        return sizes;
    }

    private enum Metric { Wall, Cpu, Comparisons, Bytes }

    private static double[] ValuesOf(BenchmarkResult[] results, string name, bool cpu) =>
        ValuesOf(results, name, cpu ? Metric.Cpu : Metric.Wall);

    private static double[] ValuesOf(BenchmarkResult[] results, string name, Metric metric)
    {
        double[] sizes = SizesOf(results, name);
        double[] values = new double[sizes.Length];
        int i = 0;
        foreach (BenchmarkResult r in results)
            if (r.TestName.StartsWith(name, StringComparison.Ordinal))
                values[i++] = metric switch
                {
                    Metric.Cpu         => r.CpuTimeMs,
                    Metric.Comparisons => r.Comparisons ?? 0,
                    Metric.Bytes       => r.AllocatedBytes,
                    _                  => r.WallClockMs
                };
        return values;
    }

    /// <summary>
    /// Curva teórica k·f(n) con k por mínimos cuadrados sobre lo medido:
    /// k = Σ(y·f) / Σ(f²). Así se compara la forma de la curva, no la velocidad del equipo.
    /// </summary>
    private static double[] FitTheory(double[] sizes, double[] measured, Func<double, double> f)
    {
        double num = 0, den = 0;
        for (int i = 0; i < sizes.Length; i++)
        {
            double fi = f(sizes[i]);
            num += measured[i] * fi;
            den += fi * fi;
        }
        double k = den > 0 ? num / den : 0;

        double[] theory = new double[sizes.Length];
        for (int i = 0; i < sizes.Length; i++) theory[i] = k * f(sizes[i]);
        return theory;
    }
}
