namespace Logistics_Management_System.UI;

/// <summary>
/// Medidas y tiempos de la interfaz (píxeles lógicos, pesos de columna y milisegundos). Complementa a
/// <see cref="Theme"/>; la configuración de negocio está en <c>AppConfig</c>.
/// </summary>
internal static class UiMetrics
{
    // Ventana
    public const int WindowWidth = 1280;
    public const int WindowHeight = 720;
    public const int ToolTipDelayMs = 400;
    public const int ToolTipDurationMs = 8000;
    public const int StatusMessageMs = 6000;
    public const int RailWidth = 216;
    public const int RailBrandHeight = 96;
    public const int RailNavHeight = 46;
    public const int RailTotalsHeight = 204;

    // Despacho
    public const int RowHighlightMs = 2000;
    public const int RegisterCardHeight = 180;
    public const int NewShipmentButtonWidth = 130;
    public const int NewShipmentButtonHeight = 34;
    public const int HideShipmentButtonWidth = 150;
    public const int SearchBoxWidth = 190;
    public const int SearchButtonWidth = 74;
    public const int SearchButtonHeight = 34;
    public const int FileButtonWidth = 96;
    public const int FileButtonHeight = 34;
    public const int RegisterButtonWidth = 124;
    public const int RegisterButtonHeight = 30;
    public const int FormButtonWidth = 74;
    public const int FormButtonHeight = 30;
    public const int ErrorLabelHeight = 17;
    public const int InputBorderExtra = 2;
    public const int FieldLabelHeight = 22;
    public const int OrderRowHeight = 30;
    public const int OrderIdColumnWeight = 55;
    public const int OrderIdColumnMinWidth = 72;
    public const int TurnColumnWeight = 55;
    public const int TurnColumnMinWidth = 66;
    public const int CustomerColumnWeight = 125;
    public const int TrackingColumnWeight = 100;
    public const int WeightColumnWeight = 90;
    public const int WeightColumnMinWidth = 90;
    public const int PriorityColumnWeight = 90;
    public const int DestinationColumnWeight = 100;
    public const int VehicleColumnWeight = 85;
    public const int StatusColumnWeight = 100;
    public const int BannerHeight = 32;
    public const int BannerIconWidth = 28;
    public const int BannerCloseWidth = 30;
    public const int BannerCloseButtonSize = 24;
    public const int FilterSeparatorHeight = 22;
    public const int ActionBarHeight = 38;
    public const int AssignButtonWidth = 132;
    public const int ActionButtonHeight = 32;
    public const int DepartButtonWidth = 70;
    public const int DeliverButtonWidth = 80;
    public const int CancelButtonWidth = 76;
    public const int UndoButtonWidth = 80;
    public const int AssignSlotWidth = 138;
    public const int VehicleCaptionWidth = 58;
    public const int VehicleComboWidth = 98;
    public const int VehicleLoadWidth = 84;
    public const int DepartSlotWidth = 76;
    public const int DeliverSlotWidth = 86;
    public const int CancelSlotWidth = 82;
    public const int UndoSlotWidth = 82;
    public const int VehicleDropDownWidth = 230;
    public const int ActionSeparatorHeight = 24;
    public const int DisabledTipMs = 4000;

    // Rutas
    public const int RouteDetailWidth = 340;
    public const int RouteHeaderRowHeight = 54;
    public const int RouteFormHeight = 162;
    public const int RouteViewHeaderHeight = 42;
    public const int MapToggleWidth = 84;
    public const int TraceToggleSlotWidth = 134;
    public const int ActiveRouteComboWidth = 200;
    public const int TraceToggleWidth = 130;
    public const int RouteNoteMinWidth = 200;
    public const int RouteNoteInset = 28;
    public const int TraceNoteHeight = 44;
    public const int TraceStepColumnWeight = 50;
    public const int TraceStepColumnMinWidth = 54;
    public const int TraceVertexColumnWeight = 150;
    public const int TraceVertexColumnMinWidth = 134;
    public const int OriginLabelWidth = 56;
    public const int SwapSlotWidth = 52;
    public const int DestinationLabelWidth = 62;
    public const int CalculateSlotWidth = 170;
    public const int SwapButtonWidth = 34;
    public const int SwapButtonHeight = 28;
    public const int CalculateButtonWidth = 150;
    public const int CalculateButtonHeight = 30;
    public const int DetailTitleHeight = 32;
    public const int DetailSummaryHeight = 74;
    public const int StepNumberWidth = 30;
    public const int RouteHintHeight = 150;
    public const int RoadPickerHeight = 38;
    public const int RoadLabelWidth = 50;
    public const int RoadButtonSlotWidth = 130;
    public const int CloseRoadButtonWidth = 120;
    public const int CloseRoadButtonHeight = 28;
    public const int NoClosedRoadsWidth = 400;
    public const int ClosedRoadLabelWidth = 110;
    public const int ClosedRoadLabelHeight = 28;
    public const int ReopenButtonWidth = 70;
    public const int ReopenButtonHeight = 26;
    public const int StepDetailHeight = 18;
    public const int StepNameHeight = 22;

    // Rendimiento
    public const int BenchmarkRunRowHeight = 60;
    public const int BenchmarkRunColumnWidth = 206;
    public const int RunButtonWidth = 190;
    public const int RunButtonHeight = 38;
    public const int ProgressHeight = 8;
    public const int ResultsHeaderHeight = 36;
    public const int TableToggleWidth = 84;
    public const int ChartsToggleWidth = 96;
    public const int ToggleHeight = 28;
    public const int BenchTestColumnWeight = 230;
    public const int BenchRecordsColumnWeight = 90;
    public const int BenchMetricColumnWeight = 120;
    public const int ChartsMinWidth = 840;
    public const int ChartsMinHeight = 520;

    // Estructuras
    public const int MaxListedItems = 300;
    public const int DispatchPreviewCount = 10;
    public const int StructureTitleHeight = 30;
    public const int StructureWhyHeight = 62;
    public const int MetaHeight = 24;
    public const int ReceptionMetaHeight = 40;
    public const int BufferNoteHeight = 34;
    public const int AuditTopHeight = 76;
    public const int FleetLabelHeight = 44;
    public const int LoadBarHeight = 10;
    public const int FleetRowGap = 6;
    public const int CompareButtonWidth = 190;
    public const int CompareButtonHeight = 30;
    public const int StructureFigureRowHeight = 46;
    public const int StructureCaptionRowHeight = 20;
    public const int StructureSearchRowHeight = 48;
    public const int StructureButtonRowHeight = 34;

    // Controles comunes
    public const int ButtonWidth = 150;
    public const int ButtonHeight = 34;
    public const int PageHeaderHeight = 70;
    public const int GridRowHeight = 36;
    public const int ColumnMinWidth = 70;

    // Controles dibujados
    public const float NodeRadius = 17f;
    public const float RoadWidth = 2.5f;
    public const int RouteAnimationMs = 15;
    public const float MapMarginLeft = 80;
    public const float MapMarginRight = 56;
    public const float MapMarginTop = 22;
    public const float MapMarginBottom = 88;
    public const int ChartMinWidth = 260;
    public const int ChartMinHeight = 210;
    public const float ChartCaptionMaxHeight = 32f;
    public const int ChartTipMs = 4000;

    // Despacho: viaje y flota
    public const int OriginCaptionWidth = 50;
    public const int CenterComboWidth = 124;
    public const int NextLabelHeight = 20;
    public const int FleetCardHeight = 168;
    public const int FleetTitleHeight = 24;
    public const int FleetCollapsedHeight = 54;
    public const int FleetRowHeight = 28;
    public const int FleetActionsWidth = 300;
    public const int FleetIdColumnWeight = 70;
    public const int FleetStatusColumnWeight = 80;
    public const int FleetNodeColumnWeight = 120;
    public const int FleetLoadColumnWeight = 130;
    public const int RelocateCaptionWidth = 74;
    public const int RelocateButtonWidth = 84;
    public const int RepairButtonWidth = 170;

    // Rutas: aristas
    public const int NodeComboWidth = 128;
    public const int WeightBoxWidth = 54;
    public const int AddRoadButtonWidth = 112;
    public const int RemoveRoadButtonWidth = 100;

    // Traza de Dijkstra: una columna por vértice
    public const int TraceDistanceColumnWeight = 54;
    public const int TraceDistanceColumnMinWidth = 52;

    // Rutas: puntos nuevos
    public const int VertexNameWidth = 120;
    public const int VertexTypeComboWidth = 92;
    public const int PercentBoxWidth = 48;
    public const int PickOnMapButtonWidth = 96;
    public const int MapPercentScale = 100;
}
