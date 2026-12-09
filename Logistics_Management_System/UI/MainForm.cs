using Logistics_Management_System.Config;
using Logistics_Management_System.Services;
using Logistics_Management_System.UI.Controls;

namespace Logistics_Management_System.UI;

/// <summary>
/// Formulario principal: riel de navegación a la izquierda y tres páginas de trabajo
/// (Despacho, Rutas, Rendimiento). La interfaz se construye por código.
///
/// NO contiene lógica de negocio ni manipula estructuras de datos directamente.
/// Toda operación se delega a <see cref="LogisticsService"/>.
/// </summary>
public sealed partial class MainForm : Form
{
    private readonly AppConfig _config;
    private readonly LogisticsService _service;
    private readonly ToolTip _tips = new() { InitialDelay = UiMetrics.ToolTipDelayMs, AutoPopDelay = UiMetrics.ToolTipDurationMs };
    private readonly System.Windows.Forms.Timer _statusTimer = new() { Interval = UiMetrics.StatusMessageMs };

    private readonly List<NavButton> _navButtons = new();
    private readonly List<Control> _pages = new();
    private ToolStripStatusLabel _lblStatus = null!;
    private Label _sumQueued = null!;
    private Label _sumOrders = null!;
    private Label _sumUndo   = null!;
    private Label _sumFleet  = null!;
    private Label _sumInRoute   = null!;
    private Label _sumDelivered = null!;

    private enum Tone { Info, Success, Warn, Error }

    public MainForm(AppConfig config)
    {
        _config = config;
        _service = LogisticsService.Create(config);

        AutoScaleMode = AutoScaleMode.Dpi;
        Text          = "Logística — Despacho y ruteo";
        Size          = new Size(UiMetrics.WindowWidth, UiMetrics.WindowHeight);
        MinimumSize   = new Size(UiMetrics.WindowWidth, UiMetrics.WindowHeight);
        StartPosition = FormStartPosition.CenterScreen;
        Font          = Theme.Body;
        BackColor     = Theme.Surface;

        BuildShell();
        LoadRoutingCombos();
        RefreshOrdersGrid();
        UpdateQueueStatus();
        SelectPage(0);
        SetResultsView(charts: false);
        SetRouteView(trace: false);

        _statusTimer.Tick += (_, _) =>
        {
            _statusTimer.Stop();
            _lblStatus.Text      = "Listo.";
            _lblStatus.ForeColor = Theme.Muted;
        };
        FormClosed += (_, _) => { _statusTimer.Dispose(); _highlightTimer.Dispose(); _tips.Dispose(); };
    }

    // ── Estructura general ───────────────────────────────────────────────────

    private void BuildShell()
    {
        Panel content = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        _pages.Add(BuildDispatchPage());
        _pages.Add(BuildRoutingPage());
        _pages.Add(BuildBenchmarkPage());
        _pages.Add(BuildStructuresPage());
        foreach (Control page in _pages)
        {
            page.Dock    = DockStyle.Fill;
            page.Padding = new Padding(24, 18, 24, 6);
            content.Controls.Add(page);
        }

        _lblStatus = new ToolStripStatusLabel("Listo.")
        {
            Spring = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted
        };
        StatusStrip strip = new() { BackColor = Theme.Card, SizingGrip = true };
        strip.Items.Add(_lblStatus);

        Controls.Add(content);
        Controls.Add(strip);
        Controls.Add(BuildRail());
        content.BringToFront(); // el área Fill se acomoda al final, tras riel y barra
    }

    private Control BuildRail()
    {
        TableLayoutPanel rail = new()
        {
            Dock = DockStyle.Left, Width = UiMetrics.RailWidth, BackColor = Theme.Rail,
            ColumnCount = 1, RowCount = 7
        };
        rail.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RailBrandHeight));   // marca
        for (int i = 0; i < 4; i++) rail.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RailNavHeight));
        rail.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // espacio
        rail.RowStyles.Add(new RowStyle(SizeType.Absolute, UiMetrics.RailTotalsHeight));  // totales

        // Marca (sin posiciones absolutas: se apila con un FlowLayoutPanel)
        FlowLayoutPanel brand = new()
        {
            Dock = DockStyle.Fill, BackColor = Theme.Rail, FlowDirection = FlowDirection.TopDown,
            WrapContents = false, Padding = new Padding(22, 26, 0, 0)
        };
        brand.Controls.Add(new Panel { BackColor = Theme.Amber, Size = new Size(30, 4), Margin = new Padding(0, 0, 0, 6) });
        brand.Controls.Add(new Label
        {
            Text = "Logística", Font = Theme.BrandTitle, ForeColor = Theme.RailText,
            AutoSize = true, Margin = new Padding(-4, 0, 0, 0)
        });
        brand.Controls.Add(new Label
        {
            Text = "Despacho y ruteo", Font = Theme.Small, ForeColor = Theme.RailMuted,
            AutoSize = true, Margin = new Padding(-1, 0, 0, 0)
        });
        rail.Controls.Add(brand, 0, 0);

        // Navegación
        (string Text, string Glyph, string Tip)[] items =
        {
            ("Despacho",    "", "Registrar y asignar envíos (Ctrl+1)"),
            ("Rutas",       "", "Calcular la ruta más corta (Ctrl+2)"),
            ("Rendimiento", "", $"Medir los algoritmos con {Count(_config.Benchmark.Sizes[0])} a {Count(_config.Benchmark.Sizes[^1])} registros (Ctrl+3)"),
            ("Estructuras", "", "Ver el contenido y la razón de cada estructura de datos (Ctrl+4)")
        };
        for (int i = 0; i < items.Length; i++)
        {
            int index = i;
            NavButton nav = new()
            {
                Text = items[i].Text, Glyph = items[i].Glyph, Dock = DockStyle.Fill,
                Margin = Padding.Empty, AccessibleName = items[i].Text
            };
            nav.Click += (_, _) => SelectPage(index);
            _tips.SetToolTip(nav, items[i].Tip);
            _navButtons.Add(nav);
            rail.Controls.Add(nav, 0, i + 1);
        }

        // Totales
        TableLayoutPanel totals = new()
        {
            Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6, Padding = new Padding(22, 0, 22, 14)
        };
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        for (int i = 0; i < 6; i++) totals.RowStyles.Add(new RowStyle(SizeType.Percent, 100f / 6));
        _sumQueued    = AddTotal(totals, 0, "En cola");
        _sumOrders    = AddTotal(totals, 1, "Registrados");
        _sumFleet     = AddTotal(totals, 2, "En vehículos");
        _sumInRoute   = AddTotal(totals, 3, "En ruta");
        _sumDelivered = AddTotal(totals, 4, "Entregados");
        _sumUndo      = AddTotal(totals, 5, "En historial");
        _tips.SetToolTip(_sumFleet, $"Pedidos cargados en la flota ({_service.Fleet.Count} vehículos), asignados o en ruta");
        _tips.SetToolTip(_sumInRoute, "Pedidos que van en camino con su vehículo");
        _tips.SetToolTip(_sumDelivered, "Pedidos ya entregados");
        _tips.SetToolTip(_sumUndo, "Acciones guardadas en la pila de auditoría que todavía se pueden deshacer");
        rail.Controls.Add(totals, 0, 6);

        return rail;
    }

    /// <summary>Cantidad con espacio como separador de miles, como en los textos de la interfaz.</summary>
    private static string Count(int value) =>
        value.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');

    private static Label AddTotal(TableLayoutPanel t, int row, string caption)
    {
        t.Controls.Add(new Label
        {
            Text = caption, ForeColor = Theme.RailMuted, Font = Theme.Small,
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft
        }, 0, row);
        Label value = new()
        {
            Text = "0", ForeColor = Theme.RailText, Font = Theme.RailFigure,
            Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, AutoSize = true
        };
        t.Controls.Add(value, 1, row);
        return value;
    }

    private void SelectPage(int index)
    {
        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Visible = i == index;
            _navButtons[i].Active = i == index;
        }
        AcceptButton = index switch
        {
            0 => _btnRegister,
            1 => _btnCalculate,
            2 => _btnRunBenchmark,
            _ => null
        };
        if (index == 0 && _dgvOrders is not null)
        {
            // Los tramos pudieron cerrarse o reabrirse en Rutas: cambian el acceso a los destinos y el turno
            RefreshDeliveryPointItems();
            RefreshOrdersGrid();
            UpdateQueueStatus();
        }
        if (index == 1) RefreshActiveRouteCombo();
        if (index == 3) RefreshStructures();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.D1: SelectPage(0); return true;
            case Keys.Control | Keys.D2: SelectPage(1); return true;
            case Keys.Control | Keys.D3: SelectPage(2); return true;
            case Keys.Control | Keys.D4: SelectPage(3); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ── Totales y estado ─────────────────────────────────────────────────────

    private void RefreshSummary()
    {
        _sumQueued.Text = _service.QueuedOrderCount.ToString();
        _sumOrders.Text = _service.GetAllOrders().Count.ToString();
        _sumFleet.Text  = _service.Fleet.TotalAssignedOrders().ToString();
        _sumUndo.Text   = _service.AuditStackDepth.ToString();
        _sumInRoute.Text   = _service.CountOrders(Domain.Enums.OrderStatus.InTransit).ToString();
        _sumDelivered.Text = _service.CountOrders(Domain.Enums.OrderStatus.Delivered).ToString();
        if (_pages.Count > 3 && _pages[3].Visible) RefreshStructures();
    }

    /// <summary>Mensaje temporal y no modal en la barra de estado.</summary>
    private void ShowStatus(string message, Tone tone)
    {
        _lblStatus.Text = message;
        _lblStatus.ForeColor = tone switch
        {
            Tone.Success => Theme.Success,
            Tone.Warn    => Theme.Warn,
            Tone.Error   => Theme.Danger,
            _            => Theme.Muted
        };
        _statusTimer.Stop();
        _statusTimer.Start();
    }
}
