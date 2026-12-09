using Logistics_Management_System.Domain.Enums;

namespace Logistics_Management_System.UI;

/// <summary>
/// Sistema visual de la aplicación: paleta, tipografía y textos de estado.
/// Todos los pares texto/fondo usados cumplen WCAG 1.4.3 (≥ 4.5:1).
/// </summary>
internal static class Theme
{
    // ── Riel de navegación (azul puerto) ─────────────────────────────────────
    public static readonly Color Rail       = Color.FromArgb(22, 50, 74);
    public static readonly Color RailHover  = Color.FromArgb(31, 66, 94);
    public static readonly Color RailActive = Color.FromArgb(38, 78, 110);
    public static readonly Color RailText   = Color.FromArgb(240, 245, 250);
    public static readonly Color RailMuted  = Color.FromArgb(170, 188, 204);

    // ── Superficies y texto ──────────────────────────────────────────────────
    public static readonly Color Surface      = Color.FromArgb(243, 245, 247);
    public static readonly Color Card         = Color.White;
    public static readonly Color Line         = Color.FromArgb(217, 223, 229);
    public static readonly Color BorderStrong = Color.FromArgb(138, 151, 164);
    public static readonly Color Ink          = Color.FromArgb(27, 39, 51);
    public static readonly Color Muted        = Color.FromArgb(87, 99, 112);

    // ── Acciones y señales ───────────────────────────────────────────────────
    public static readonly Color Primary      = Color.FromArgb(11, 99, 181);
    public static readonly Color PrimaryHover = Color.FromArgb(9, 82, 150);
    public static readonly Color Amber        = Color.FromArgb(242, 178, 51);
    public static readonly Color Success      = Color.FromArgb(20, 107, 58);
    public static readonly Color Warn         = Color.FromArgb(138, 75, 0);
    public static readonly Color Danger       = Color.FromArgb(160, 30, 24);
    public static readonly Color HighlightBack     = Color.FromArgb(255, 244, 204);   // fila afectada por la última acción
    public static readonly Color HighlightSelected = Color.FromArgb(255, 232, 160);   // la misma, si además está seleccionada
    public static readonly Color DisabledBack = Color.FromArgb(225, 229, 233);
    public static readonly Color DisabledText = Color.FromArgb(84, 92, 100);

    // ── Detalles de controles, series de gráficas y mapa ─────────────────────
    public static readonly Color ButtonHover = Color.FromArgb(236, 241, 246);
    public static readonly Color SeriesAmber = Color.FromArgb(176, 112, 0);
    public static readonly Color SeriesTeal = Color.FromArgb(0, 128, 96);
    public static readonly Color Track = Color.FromArgb(230, 234, 238);
    public static readonly Color GridSelection = Color.FromArgb(222, 235, 248);
    public static readonly Color StripeBack = Color.FromArgb(249, 250, 252);
    public static readonly Color GridHeader = Color.FromArgb(236, 240, 244);
    public static readonly Color ExpressBack = Color.FromArgb(253, 235, 196);
    public static readonly Color ExpressText = Color.FromArgb(107, 63, 0);
    public static readonly Color Road = Color.FromArgb(150, 163, 176);
    public static readonly Color RoadClosed = Color.FromArgb(196, 40, 32);
    public static readonly Color MapDot = Color.FromArgb(226, 231, 236);

    // ── Tipografía ───────────────────────────────────────────────────────────
    public static readonly Font Body      = new("Segoe UI", 9.5f);
    public static readonly Font Semibold  = new("Segoe UI Semibold", 9.5f);
    public static readonly Font Small     = new("Segoe UI", 8.5f);
    public static readonly Font SmallBold = new("Segoe UI Semibold", 8.5f);
    public static readonly Font CardTitle = new("Segoe UI Semibold", 11.5f);
    public static readonly Font PageTitle = new("Segoe UI Semibold", 18f);
    public static readonly Font Figure    = new("Segoe UI Semibold", 22f);
    public static readonly Font Mono      = new("Consolas", 10f);
    public static readonly Font Icons     = new("Segoe MDL2 Assets", 13f);
    public static readonly Font BrandTitle = new("Segoe UI Semibold", 15f);
    public static readonly Font RailFigure = new("Segoe UI Semibold", 12f);
    public static readonly Font BannerIcon = new("Segoe UI Symbol", 11f);
    public static readonly Font BannerClose = new("Segoe UI Symbol", 9f);

    // ── Etiquetas (chips) de estado y prioridad ──────────────────────────────
    public static (Color Back, Color Fore) Chip(string text) => text switch
    {
        "Express"     => (Color.FromArgb(253, 235, 196), Color.FromArgb(107, 63, 0)),
        "Estándar"    => (Color.FromArgb(230, 234, 238), Color.FromArgb(62, 74, 86)),
        "Pendiente"   => (Color.FromArgb(230, 234, 238), Color.FromArgb(62, 74, 86)),
        "Asignado"    => (Color.FromArgb(255, 241, 214), Color.FromArgb(107, 63, 0)),
        "En ruta"     => (Color.FromArgb(221, 234, 247), Color.FromArgb(11, 79, 143)),
        "Entregado"   => (Color.FromArgb(220, 241, 228), Color.FromArgb(20, 83, 45)),
        "Cancelado"   => (Color.FromArgb(251, 227, 225), Color.FromArgb(140, 29, 24)),
        _             => (Color.FromArgb(230, 234, 238), Color.FromArgb(62, 74, 86))
    };

    public static string PriorityText(ShipmentPriority p) =>
        p == ShipmentPriority.Express ? "Express" : "Estándar";

    public static string StatusText(OrderStatus s) => Domain.Entities.OrderStatusRules.NameOf(s);

    public static string NodeTypeText(LogisticsNodeType t) => t switch
    {
        LogisticsNodeType.DistributionCenter => "Centro de distribución",
        LogisticsNodeType.Warehouse          => "Almacén",
        _                                    => "Punto de entrega"
    };
}
