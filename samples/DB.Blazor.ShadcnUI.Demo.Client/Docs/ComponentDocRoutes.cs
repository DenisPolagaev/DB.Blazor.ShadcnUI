namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>
/// Maps a component docs slug to the one documentation component that renders it. Rendering all
/// 60+ docs parts on every page used to construct and initialize every example model even when
/// 59 of them matched nothing; the dispatcher keeps each navigation to a single part.
/// </summary>
internal static class ComponentDocRoutes
{
    private static readonly Dictionary<string, Type> Routes = Build();

    public static Type? TypeFor(string? slug) =>
        slug is not null && Routes.TryGetValue(slug, out var type) ? type : null;

    private static Dictionary<string, Type> Build()
    {
        var routes = new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase);

        void Add(Type type, params string[] slugs)
        {
            foreach (var slug in slugs)
            {
                routes[slug] = type;
            }
        }

        Add(typeof(PrimitiveDocs), "alert", "avatar", "badge", "button", "card", "kbd", "progress",
            "separator", "skeleton", "spinner");
        Add(typeof(DirectionDocs), "direction");
        Add(typeof(ToastDocs), "toast");
        Add(typeof(FormDocs), "checkbox", "input", "label", "native-select", "radio-group", "select",
            "switch", "textarea");
        Add(typeof(ComboboxDocs), "combobox");
        Add(typeof(DataDocs), "accordion", "breadcrumb", "pagination", "table", "tabs");
        Add(typeof(OverlayDocs), "alert-dialog", "command", "context-menu", "dialog", "drawer",
            "dropdown-menu", "menubar", "popover", "sheet", "tooltip");
        Add(typeof(SidebarDocs), "sidebar");
        Add(typeof(LayoutDocs), "aspect-ratio", "button-group", "collapsible", "empty", "field",
            "hover-card", "input-group", "input-otp", "item", "scroll-area", "slider", "sonner",
            "toggle", "toggle-group");
        Add(typeof(TypographyDocs), "typography");
        Add(typeof(AiDocs), "attachment", "bubble", "marker", "message", "message-scroller",
            "questionnaire", "trace");
        Add(typeof(AiFamilyDocs), "ai");
        Add(typeof(DataTableDocs), "data-table");
        Add(typeof(CalendarDocs), "calendar");
        Add(typeof(MediaDocs), "carousel", "resizable");
        Add(typeof(ChartDocs), "chart");
        Add(typeof(CodeBlockDocs), "code-block");
        Add(typeof(NavigationMenuDocs), "navigation-menu");
        Add(typeof(P0NumberFieldDocs), "number-field");
        Add(typeof(P0RatingDocs), "rating");
        Add(typeof(P0PhoneInputDocs), "phone-input");
        Add(typeof(P0TimePickerDocs), "time-picker");
        Add(typeof(P0FileUploadDocs), "file-upload");
        Add(typeof(P0BarcodeDocs), "barcode");
        Add(typeof(P0StepperDocs), "stepper");
        Add(typeof(P0ColorPickerDocs), "color-picker");
        Add(typeof(P0TreeDocs), "tree");
        Add(typeof(P0SortableDocs), "sortable");
        Add(typeof(P0ScrollSpyDocs), "scroll-spy");
        Add(typeof(P0ActionBarDocs), "action-bar");
        Add(typeof(P1LiveRegionDocs), "live-region");
        Add(typeof(P1RelativeTimeDocs), "relative-time");
        Add(typeof(P1TimelineDocs), "timeline");
        Add(typeof(P1CropperDocs), "cropper");
        Add(typeof(P1SignaturePadDocs), "signature-pad");
        Add(typeof(P1DatePickerDocs), "date-picker");
        Add(typeof(P1RichTextEditorDocs), "rich-text-editor");
        Add(typeof(P1PdfDocumentDocs), "pdf-document");
        Add(typeof(P1EventCalendarDocs), "event-calendar");
        Add(typeof(P1KanbanDocs), "kanban");
        Add(typeof(P1MediaPlayerDocs), "media-player");
        Add(typeof(P1LiveWaveformDocs), "live-waveform");
        Add(typeof(P1VoiceInputDocs), "voice-input");
        Add(typeof(P1VoicePickerDocs), "voice-picker");
        Add(typeof(P1EmojiPickerDocs), "emoji-picker");
        Add(typeof(P1TourDocs), "tour");
        Add(typeof(P1PromptInputDocs), "prompt-input");
        Add(typeof(P1MarkdownDocs), "markdown");
        Add(typeof(P1ThemeServiceDocs), "theme-service");
        Add(typeof(P2PivotTableDocs), "pivot-table");
        Add(typeof(P2DockDocs), "dock");
        Add(typeof(P2TextAnimateDocs), "text-animate");
        Add(typeof(P2QueryBuilderDocs), "query-builder");
        Add(typeof(P2MentionDocs), "mention");
        Add(typeof(P2MarkdownEditorDocs), "markdown-editor");
        Add(typeof(P2DurationPickerDocs), "duration-picker");
        Add(typeof(P3ContributionGraphDocs), "contribution-graph");
        Add(typeof(P3ResponseStreamDocs), "response-stream");
        Add(typeof(P3TranscriptViewerDocs), "transcript-viewer");
        Add(typeof(P3SpreadsheetDocs), "spreadsheet");
        Add(typeof(P3VirtualKeyboardDocs), "virtual-keyboard");
        Add(typeof(IconsDocs), "icons");
        Add(typeof(ValidationDocs), "validation");
        return routes;
    }
}
