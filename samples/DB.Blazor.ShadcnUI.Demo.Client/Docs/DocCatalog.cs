namespace DB.Blazor.ShadcnUI.Demo.Client.Docs;

/// <summary>One entry of the docs sidebar: the same order and names as shadcn/ui's component list.</summary>
public sealed record DocEntry(string Slug, string Name, string Description);

/// <summary>A registry block: the page, its title/description and the category it is browsed under.</summary>
public sealed record BlockEntry(string Slug, string Name, string Description, string Category);

/// <summary>One logic group of the catalogue: the sidebar and the index render these in order.</summary>
public sealed record DocGroup(string Slug, string Name, string Description, IReadOnlyList<DocEntry> Entries);

/// <summary>One logic group of the registry blocks (<c>/blocks</c>).</summary>
public sealed record BlockGroup(string Slug, string Name, string Description, IReadOnlyList<BlockEntry> Entries);

/// <summary>A chart-gallery example (`registry/new-york-v4/charts`).</summary>
public sealed record ChartEntry(string Slug, string Name, string Type, bool FullWidth, string Component);

/// <summary>A glyph graph (`mdxcn` registry): text figures drawn with characters, not SVG.</summary>
public sealed record GraphEntry(string Slug, string Name, string Description);

/// <summary>
/// The catalogue the sidebar and the component index are generated from — only components that are
/// actually ported, so the site never links to a page that does not exist.
/// </summary>
public static class DocCatalog
{
    public static readonly IReadOnlyList<DocEntry> Components =
    [
        new("action-bar", "Action Bar", "A floating toolbar for the current text selection or an explicit selection mode."),
        new("ai", "AI Elements", "Typed conversation primitives for AI agents: tool calls, reasoning, sources, plans, queues, confirmations and chat."),
        new("aspect-ratio", "Aspect Ratio", "Displays content within a desired ratio."),
        new("accordion", "Accordion", "A vertically stacked set of interactive headings that each reveal a section of content."),
        new("alert", "Alert", "Displays a callout for user attention."),
        new("alert-dialog", "Alert Dialog", "A modal dialog that interrupts the user with important content and expects a response."),
        new("attachment", "Attachment", "Displays a file or image attachment with media, metadata, upload state, and actions."),
        new("avatar", "Avatar", "An image element with a fallback for representing the user."),
        new("badge", "Badge", "Displays a badge or a component that looks like a badge."),
        new("barcode", "Barcode", "Renders 1D barcodes as SVG — Code 128, EAN, UPC, Code 39 and more."),
        new("breadcrumb", "Breadcrumb", "Displays the path to the current resource using a hierarchy of links."),
        new("bubble", "Bubble", "Displays conversational content in a message bubble. Supports variants, alignment, grouping, reactions, and collapsible content."),
        new("button-group", "Button Group", "A container that groups related buttons together with consistent styling."),
        new("button", "Button", "Displays a button or a component that looks like a button."),
        new("calendar", "Calendar", "A calendar component that allows users to select a date or a range of dates."),
        new("card", "Card", "Displays a card with header, content, and footer."),
        new("carousel", "Carousel", "A carousel with motion and swipe built using CSS scroll snap."),
        new("chart", "Chart", "Beautiful charts built with SVG, without a charting library."),
        new("code-block", "Code Block", "Displays code with optional syntax highlighting, line numbers, diffs and actions."),
        new("collapsible", "Collapsible", "An interactive component which expands/collapses a panel."),
        new("color-picker", "Color Picker", "A popover color picker with hex, RGB, HSL and OKLCH values."),
        new("checkbox", "Checkbox", "A control that allows the user to toggle between checked and not checked."),
        new("command", "Command", "Fast, composable, unstyled command menu for building command palettes."),
        new("combobox", "Combobox", "Autocomplete input and command palette with a list of suggestions."),
        new("context-menu", "Context Menu", "Displays a menu to the user — triggered by a right click."),
        new("cropper", "Cropper", "An image cropper with pan, zoom, rotation, aspect ratio and shaped crop areas."),
        new("data-table", "Data Table", "Powerful table and datagrids built using the Table components."),
        new("date-picker", "Date Picker", "A date picker component with range and presets."),
        new("dialog", "Dialog", "A window overlaid on either the primary window or another dialog window."),
        new("direction", "Direction", "A provider component that sets the text direction for your application."),
        new("dropdown-menu", "Dropdown Menu", "Displays a menu to the user — such as a set of actions or functions — triggered by a button."),
        new("drawer", "Drawer", "A drawer component for React."),
        new("emoji-picker", "Emoji Picker", "A searchable emoji picker with categories, shortcodes, skin tones and virtualization."),
        new("empty", "Empty", "Use the Empty component to display an empty state."),
        new("event-calendar", "Event Calendar", "Month, week, day, agenda and year views with drag, resize and server data."),
        new("field", "Field", "Combine labels, controls, and help text to compose accessible form fields."),
        new("file-upload", "File Upload", "A dropzone and queue for selecting, validating and uploading files."),
        new("hover-card", "Hover Card", "For sighted users to preview content available behind a link."),
        new("input-otp", "Input OTP", "Accessible one-time password component with copy paste functionality."),
        new("input-group", "Input Group", "A set of composable input components for building rich form controls."),
        new("input", "Input", "Displays a form input field or a component that looks like an input field."),
        new("item", "Item", "A flexible component for displaying an item in a container."),
        new("kanban", "Kanban", "A drag-and-drop board with columns, cards, WIP limits and keyboard moves."),
        new("kbd", "Kbd", "Used to display keyboard keys or shortcuts."),
        new("label", "Label", "Renders an accessible label associated with controls."),
        new("live-region", "Live Region", "An ARIA live announcer for asynchronous status and validation messages."),
        new("live-waveform", "Live Waveform", "A microphone level visualizer for recording and voice activity."),
        new("marker", "Marker", "Displays an inline status, system note, bordered row, or labeled separator in a conversation."),
        new("markdown", "Markdown", "Renders Markdown, GFM tables and task lists, code blocks and streamed content."),
        new("media-player", "Media Player", "An audio/video player with a playlist, progress, volume and fullscreen."),
        new("menubar", "Menubar", "A visually persistent menu common in desktop applications."),
        new("message-scroller", "Message Scroller", "A chat scroll container that anchors turns, opens saved transcripts, follows streamed responses, loads history without jumping, and jumps to any message."),
        new("message", "Message", "Displays a message in a conversation, with optional avatar, header, footer, and alignment."),
        new("native-select", "Native Select", "A native select element with a custom chevron and consistent styling."),
        new("navigation-menu", "Navigation Menu", "A collection of links for navigating websites."),
        new("number-field", "Number Field", "A number input with formatted values, steppers, clamping and precision."),
        new("pagination", "Pagination", "Pagination with page navigation, next and previous links."),
        new("pdf-document", "PDF Document", "Printable A4/Letter documents, invoices, reports and tables."),
        new("phone-input", "Phone Input", "A phone number field with country selection, formatting and validation."),
        new("popover", "Popover", "Displays rich content in a portal, triggered by a button."),
        new("progress", "Progress", "Displays an indicator showing the completion progress of a task."),
        new("prompt-input", "Prompt Input", "A message composer with attachments, auto-grow, submit and stop."),
        new("questionnaire", "Questionnaire", "A multi-step questionnaire with choices, freeform input and validation."),
        new("radio-group", "Radio Group", "A set of checkable buttons — known as radio buttons — where no more than one can be checked at a time."),
        new("rating", "Rating", "A star rating with hover preview, half precision and keyboard support."),
        new("relative-time", "Relative Time", "A live-updating relative timestamp with an absolute tooltip."),
        new("resizable", "Resizable", "Accessible resizable panel groups and layouts with keyboard support."),
        new("rich-text-editor", "Rich Text Editor", "A contenteditable editor with formatting, tables, source mode and undo/redo."),
        new("scroll-area", "Scroll Area", "Augments native scroll functionality for custom, cross-browser styling."),
        new("scroll-spy", "Scroll Spy", "Highlights the section currently in view and scrolls to anchors."),
        new("select", "Select", "Displays a list of options for the user to pick from, triggered by a button."),
        new("separator", "Separator", "Visually or semantically separates content."),
        new("sheet", "Sheet", "Extends the Dialog component to display content that complements the main content of the screen."),
        new("sidebar", "Sidebar", "A composable, themeable and customizable sidebar component."),
        new("signature-pad", "Signature Pad", "A canvas signature pad with undo, clear and PNG export."),
        new("skeleton", "Skeleton", "Use to show a placeholder while content is loading."),
        new("slider", "Slider", "An input where the user selects a value from within a given range."),
        new("sonner", "Sonner", "An opinionated toast component for React."),
        new("sortable", "Sortable", "A drag-and-drop list with pointer and keyboard reordering."),
        new("spinner", "Spinner", "An indicator that can be used to show a loading state."),
        new("stepper", "Stepper", "A sequence of steps that shows progress through a task."),
        new("switch", "Switch", "A control that allows the user to toggle between checked and not checked."),
        new("table", "Table", "A responsive table component."),
        new("tabs", "Tabs", "A set of layered sections of content — known as tab panels — that are displayed one at a time."),
        new("textarea", "Textarea", "Displays a form textarea or a component that looks like a textarea."),
        new("theme-service", "Theme Service", "Preset, dark-mode and WCAG persistence with cookie and query-string support."),
        new("time-picker", "Time Picker", "A time field with an editable input and hour, minute and second columns."),
        new("timeline", "Timeline", "A vertical or horizontal timeline of events with states and rich content."),
        new("toast", "Toast", "A succinct message that is displayed temporarily."),
        new("tour", "Tour", "A guided overlay that walks through targets with steps, progress and keyboard control."),
        new("toggle", "Toggle", "A two-state button that can be either on or off."),
        new("toggle-group", "Toggle Group", "A set of two-state buttons that can be toggled on or off."),
        new("tooltip", "Tooltip", "A popup that displays information related to an element when the element receives keyboard focus or the mouse hovers over it."),
        new("trace", "Trace", "The building block for reasoning, tool calls, sources and more."),
        new("tree", "Tree", "A hierarchical list with expansion, selection and tri-state checking."),
        new("typography", "Typography", "Styles for headings, paragraphs, lists, etc."),
        new("icons", "Icons", "Switch the glyph set of every component for Lucide, Tabler, Hugeicons, Phosphor or Remixicon."),
        new("validation", "Validation", "Renderless required, length, range, regex, compare and custom validators for the ambient EditForm."),
        new("gantt", "Gantt", "An interactive Gantt timeline with dependencies, milestones, drag and resize."),
        new("compare-slider", "Compare Slider", "A before/after image comparison slider with keyboard control."),
        new("cascader", "Cascader", "A hierarchical picker with drill-down columns, search and asynchronous levels."),
        new("credit-card-input", "Credit Card Input", "Card number, expiry and CVC with brand detection and Luhn validation."),
        new("query-builder", "Query Builder", "Nested AND/OR rules with typed values and SQL preview."),
        new("mention", "Mention", "Textarea mentions with an @ trigger, async suggestions and keyboard navigation."),
        new("contribution-graph", "Contribution Graph", "A GitHub-style contribution calendar with levels and tooltips."),
        new("transcript-viewer", "Transcript Viewer", "Transcript segments with timestamps, active playback and seek."),
        new("response-stream", "Response Stream", "Reveals streamed text character by character with a cursor."),
        new("marquee", "Marquee", "An infinite scrolling marquee for logos, cards or testimonials."),
        new("number-ticker", "Number Ticker", "An animated number counter with formatting and easing."),
        new("dock", "Dock", "A macOS-style magnifying dock for navigation and actions."),
        new("confetti", "Confetti", "A canvas confetti burst for celebrations."),
        new("text-animate", "Text Animate", "Typing, rotate, morph and per-character text animations."),
        new("background-pattern", "Background Pattern", "Grid, dots, retro-grid, meteor and gradient backgrounds."),
        new("pivot-table", "Pivot Table", "A data-driven pivot table with nested headers, aggregates and totals."),
        new("markdown-editor", "Markdown Editor", "Markdown editing with toolbar, split preview and source mode."),
        new("duration-picker", "Duration Picker", "A TimeSpan picker for days, hours, minutes and seconds."),
        new("spreadsheet", "Spreadsheet", "A spreadsheet grid with formulas, CSV and XLSX import/export."),
        new("virtual-keyboard", "Virtual Keyboard", "An on-screen keyboard for kiosks, terminals and accessibility."),
        new("voice-input", "Voice Input", "Speech-to-text dictation with interim transcripts and microphone selection."),
        new("voice-picker", "Voice Picker", "A voice list with language metadata and speech preview."),
    ];

    /// <summary>
    /// The AI Elements patterns, in the upstream <c>content/docs/ai-elements</c> meta order. They are
    /// compositions of ported components, so they get their own docs section rather than a registry
    /// family.
    /// </summary>
    public static readonly IReadOnlyList<DocEntry> AiElements =
    [
        new("chain-of-thought", "Chain of Thought", "Displays a summary that expands into the steps an agent took."),
        new("chat", "Chat", "The thread. Message Scroller keeps your place while the reply streams."),
        new("checkpoint", "Checkpoint", "Marks a point in the conversation you can return to."),
        new("confirmation", "Confirmation", "Asks for approval before a tool runs."),
        new("context", "Context", "How much of the context window the conversation has used."),
        new("file-tree", "File Tree", "The files the agent changed, as a folder tree."),
        new("inline-citation", "Inline Citation", "A source in the sentence that opens on hover."),
        new("message", "Message", "One turn. The person's message, and the agent's reply with its actions."),
        new("model-selector", "Model Selector", "Two menus. One picks the model the agent runs, the other picks how hard it thinks."),
        new("plan", "Plan", "Displays the steps the agent plans to take, and how far it has got."),
        new("prompt-input", "Prompt Input", "A message field with attachments and a send button."),
        new("queue", "Queue", "Displays the agent's todo list, split into what is left and what is done."),
        new("reasoning", "Reasoning", "Displays the agent's thinking as it streams."),
        new("sources", "Sources", "Displays the links the agent used for a reply."),
        new("stack-trace", "Stack Trace", "Displays a failed tool call and its stack frames."),
        new("subagent", "Subagent", "Displays a subagent run, with its tool calls and result."),
        new("suggestion", "Suggestion", "A short prompt you can send to the agent in one click."),
        new("task", "Task", "Displays the steps the agent takes, as it takes them."),
        new("terminal", "Terminal", "Displays a command the agent runs, with its output as it streams."),
        new("test-results", "Test Results", "Displays a test run by the agent, with its suites and failures."),
        new("tool", "Tool", "Displays a tool call the agent makes, from input to output."),
    ];

    /// <summary>
    /// The top-level guides from `content/docs`: the introduction, theming, typeset, dark mode, RTL
    /// and the CSS utilities. They are pages rather than registry families, so the sidebar lists them
    /// in their own groups and the dispatcher routes them by slug.
    /// </summary>
    public static readonly IReadOnlyList<DocEntry> Guides =
    [
        new("introduction", "Introduction", "shadcn/ui is a set of beautifully-designed, accessible components and a code distribution platform. Works with your favorite frameworks and AI models. Open Source. Open Code."),
        new("installation", "Getting Started", "Install DB.Blazor.ShadcnUI in a Blazor Server, WebAssembly or MAUI Blazor app."),
        new("theming", "Theming", "Using CSS variables and theme tokens."),
        new("typeset", "Typeset", "A styling system for HTML and rendered markdown, from blog posts to streaming chat. One CSS file you own."),
        new("dark-mode", "Dark Mode", "Adding dark mode to your site."),
        new("rtl", "RTL", "Right-to-left support for shadcn/ui components."),
        new("mcp", "MCP Server", "Browse, search and read the component catalogue from an AI assistant."),
        new("skills", "Skills", "Give an AI assistant project-aware rules for DB.Blazor.ShadcnUI."),
        new("parameter-parity", "Parameter Parity", "The 0.6.0 form, overlay, data and accessibility parameters in one working page."),
        new("release-07", "Release 0.7", "QR, multi Select, inline pickers, searchable Tree and the dialog service in one working page."),
        new("utils/scroll-fade", "scroll-fade", "Utilities for adding a fade effect to the edges of a scroll container."),
        new("utils/shimmer", "shimmer", "Utilities for adding a shimmer effect to text elements."),
    ];

    /// <summary>
    /// Every block the Blocks package ships: the shadcn/ui registry blocks
    /// (`registry/bases/radix/blocks`), the twblocks marketing sections and the blocks.so
    /// application screens. The category metadata hides the `preview-*` theme galleries and puts
    /// dashboard/authentication behind the featured slots.
    /// </summary>
    public static readonly IReadOnlyList<BlockEntry> Blocks =
    [
        new("sidebar-01", "Sidebar 01", "A simple sidebar with navigation grouped by section.", "sidebar"),
        new("sidebar-02", "Sidebar 02", "A sidebar with collapsible sections.", "sidebar"),
        new("sidebar-03", "Sidebar 03", "A sidebar with submenus.", "sidebar"),
        new("sidebar-04", "Sidebar 04", "A floating sidebar with submenus.", "sidebar"),
        new("sidebar-05", "Sidebar 05", "A sidebar with collapsible submenus.", "sidebar"),
        new("sidebar-06", "Sidebar 06", "A sidebar with submenus as dropdowns.", "sidebar"),
        new("sidebar-07", "Sidebar 07", "A sidebar that collapses to icons.", "sidebar"),
        new("sidebar-08", "Sidebar 08", "An inset sidebar with secondary navigation.", "sidebar"),
        new("sidebar-09", "Sidebar 09", "Collapsible nested sidebars.", "sidebar"),
        new("sidebar-10", "Sidebar 10", "A sidebar in a popover.", "sidebar"),
        new("sidebar-11", "Sidebar 11", "A sidebar with a collapsible file tree.", "sidebar"),
        new("sidebar-12", "Sidebar 12", "A sidebar with a calendar.", "sidebar"),
        new("sidebar-13", "Sidebar 13", "A sidebar in a dialog.", "sidebar"),
        new("sidebar-14", "Sidebar 14", "A sidebar on the right.", "sidebar"),
        new("sidebar-15", "Sidebar 15", "A left and right sidebar.", "sidebar"),
        new("sidebar-16", "Sidebar 16", "A sidebar with a sticky site header.", "sidebar"),
        new("login-01", "Login 01", "A simple login form.", "login"),
        new("login-02", "Login 02", "A two column login page with a cover image.", "login"),
        new("login-03", "Login 03", "A login page with a muted background color.", "login"),
        new("login-04", "Login 04", "A login page with form and image.", "login"),
        new("login-05", "Login 05", "A simple email-only login page.", "login"),
        new("signup-01", "Signup 01", "A simple signup form.", "signup"),
        new("signup-02", "Signup 02", "A two column signup page with a cover image.", "signup"),
        new("signup-03", "Signup 03", "A signup page with a muted background color.", "signup"),
        new("signup-04", "Signup 04", "A signup page with form and image.", "signup"),
        new("signup-05", "Signup 05", "A simple signup form with social providers.", "signup"),
        new("dashboard-01", "Dashboard 01", "A dashboard with sidebar, charts and data table.", "dashboard"),
        new("hero-01", "Hero 01", "A centered hero with a launch badge and two calls to action.", "hero"),
        new("hero-02", "Hero 02", "A centered hero with an outline badge.", "hero"),
        new("hero-03", "Hero 03", "A split hero with a media panel.", "hero"),
        new("hero-04", "Hero 04", "A split hero with a three-panel media grid.", "hero"),
        new("hero-05", "Hero 05", "A centered hero with a rotating headline word.", "hero"),
        new("cta-01", "CTA 01", "A muted call-to-action band inside the container.", "cta"),
        new("cta-02", "CTA 02", "A full-width muted call-to-action band.", "cta"),
        new("feature-01", "Feature 01", "A bordered feature panel with a checklist.", "feature"),
        new("feature-02", "Feature 02", "A feature section with a six-item checklist grid.", "feature"),
        new("feature-03", "Feature 03", "A feature row with the media panel first.", "feature"),
        new("feature-04", "Feature 04", "A feature row with the copy first.", "feature"),
        new("feature-05", "Feature 05", "A three-column feature card grid.", "feature"),
        new("feature-06", "Feature 06", "A bento feature grid with two wide cards.", "feature"),
        new("feature-07", "Feature 07", "A four-column bento feature grid.", "feature"),
        new("feature-08", "Feature 08", "A feature block with a screenshot carousel.", "feature"),
        new("feature-09", "Feature 09", "A feature block with a light/dark comparison slider.", "feature"),
        new("stats-01", "Stats 01", "Four metric cards in a single row.", "stats"),
        new("stats-02", "Stats 02", "A split section with four metric cards.", "stats"),
        new("case-01", "Case 01", "A logo carousel for social proof.", "case"),
        new("case-02", "Case 02", "A fading logo carousel beside a title.", "case"),
        new("pricing-01", "Pricing 01", "Three pricing cards with a highlighted plan.", "pricing"),
        new("pricing-02", "Pricing 02", "A pricing comparison matrix.", "pricing"),
        new("faq-01", "FAQ 01", "A split FAQ with an accordion and contact action.", "faq"),
        new("faq-02", "FAQ 02", "A centered FAQ with a full-width accordion.", "faq"),
        new("testimonials-01", "Testimonials 01", "A testimonial carousel with author avatars.", "testimonials"),
        new("header-01", "Header 01", "A sticky header with a navigation menu and mobile drawer.", "shell"),
        new("footer-01", "Footer 01", "A dark footer with a link grid and legal links.", "shell"),
        new("contact-01", "Contact 01", "A contact section with a meeting form and date picker.", "shell"),
        new("blog-01", "Blog 01", "A four-card latest-articles grid.", "shell"),
        new("blog-02", "Blog 02", "A featured article with two secondary posts.", "shell"),
        new("metrics-01", "Metrics 01", "Four KPI cards joined into a single segmented panel.", "metrics"),
        new("metrics-02", "Metrics 02", "Three KPI cards with trend badges and previous values.", "metrics"),
        new("metrics-03", "Metrics 03", "Four compact KPI cards with a change figure.", "metrics"),
        new("metrics-04", "Metrics 04", "Three KPI cards with trend badges.", "metrics"),
        new("metrics-05", "Metrics 05", "Three KPI cards with a link footer.", "metrics"),
        new("metrics-06", "Metrics 06", "Regional revenue cards with goal progress bars.", "metrics"),
        new("metrics-07", "Metrics 07", "Plan usage rings for workspaces, dashboards and storage.", "metrics"),
        new("metrics-08", "Metrics 08", "Budget usage rings per department.", "metrics"),
        new("metrics-09", "Metrics 09", "Four quota cards with progress bars.", "metrics"),
        new("metrics-10", "Metrics 10", "Three stock cards with an area sparkline.", "metrics"),
        new("metrics-11", "Metrics 11", "Resource usage cards with a budget dialog.", "metrics"),
        new("metrics-12", "Metrics 12", "A usage list with per-row rings.", "metrics"),
        new("metrics-13", "Metrics 13", "A segmented storage bar with a legend.", "metrics"),
        new("metrics-14", "Metrics 14", "A monthly usage card with a resource breakdown.", "metrics"),
        new("metrics-15", "Metrics 15", "An investment growth projection list.", "metrics"),
        new("form-layout-01", "Form Layout 01", "A registration form in a six-column grid.", "forms"),
        new("form-layout-02", "Form Layout 02", "A settings form with sections, selects and radio options.", "forms"),
        new("form-layout-03", "Form Layout 03", "A settings form with checkbox groups.", "forms"),
        new("form-layout-04", "Form Layout 04", "An early-access form with workspace package cards.", "forms"),
        new("form-layout-05", "Form Layout 05", "A workspace form with a plan picker and summary panel.", "forms"),
        new("onboarding-01", "Onboarding 01", "An expandable getting-started checklist.", "onboarding"),
        new("onboarding-02", "Onboarding 02", "A four-step setup checklist with progress.", "onboarding"),
        new("onboarding-03", "Onboarding 03", "A store setup stepper with progress.", "onboarding"),
        new("onboarding-04", "Onboarding 04", "A backend quick-start accordion.", "onboarding"),
        new("onboarding-05", "Onboarding 05", "A project activity timeline.", "onboarding"),
        new("onboarding-06", "Onboarding 06", "A deployment progress timeline.", "onboarding"),
        new("onboarding-07", "Onboarding 07", "A data migration run with live progress and logs.", "onboarding"),
        new("preview", "Preview", "The UI-elements preview block used by the theme gallery.", "preview"),
        new("preview-02", "Preview 02", "The commerce-dashboard preview block used by the theme gallery.", "preview"),
        new("preview-03", "Preview 03", "The chat-workspace preview block used by the theme gallery.", "preview"),
    ];

    /// <summary>
    /// The blocks grouped by what they are for, in the order the sidebar and the index show them.
    /// The group names match the registry folders (Sidebar, Login, Signup) so the left navigation
    /// reads like the components one: one page per group with every example on it.
    /// </summary>
    private static readonly (string Slug, string Name, string Description, string[] Slugs)[] BlockGroupOrder =
    [
        ("sidebar", "Sidebar", "Navigation shells: collapsible, floating, inset and nested sidebars.",
        [
            "sidebar-01", "sidebar-02", "sidebar-03", "sidebar-04", "sidebar-05", "sidebar-06", "sidebar-07",
            "sidebar-08", "sidebar-09", "sidebar-10", "sidebar-11", "sidebar-12", "sidebar-13", "sidebar-14",
            "sidebar-15", "sidebar-16",
        ]),
        ("login", "Login", "Sign-in pages with forms, cover images and social providers.",
        [
            "login-01", "login-02", "login-03", "login-04", "login-05",
        ]),
        ("signup", "Signup", "Registration pages that pair with the login screens.",
        [
            "signup-01", "signup-02", "signup-03", "signup-04", "signup-05",
        ]),
        ("dashboard", "Dashboard", "An application shell with a sidebar, cards, charts and a data table.",
        [
            "dashboard-01",
        ]),
        ("marketing-hero", "Hero & CTA", "Opening sections and closing calls to action.",
        [
            "hero-01", "hero-02", "hero-03", "hero-04", "hero-05", "cta-01", "cta-02",
        ]),
        ("marketing-features", "Features & Stats", "Feature grids, metric cards and customer logos.",
        [
            "feature-01", "feature-02", "feature-03", "feature-04", "feature-05", "feature-06", "feature-07",
            "feature-08", "feature-09", "stats-01", "stats-02", "case-01", "case-02",
        ]),
        ("marketing-pricing", "Pricing, FAQ & Testimonials", "Plans, answers and social proof.",
        [
            "pricing-01", "pricing-02", "faq-01", "faq-02", "testimonials-01",
        ]),
        ("marketing-shell", "Header, Footer & Content", "Site chrome and the pages it frames.",
        [
            "header-01", "footer-01", "contact-01", "blog-01", "blog-02",
        ]),
        ("metrics", "Metrics", "KPI, usage and quota cards for dashboards and settings.",
        [
            "metrics-01", "metrics-02", "metrics-03", "metrics-04", "metrics-05", "metrics-06", "metrics-07",
            "metrics-08", "metrics-09", "metrics-10", "metrics-11", "metrics-12", "metrics-13", "metrics-14",
            "metrics-15",
        ]),
        ("forms", "Forms", "Complete form layouts: registration, settings, plans and early access.",
        [
            "form-layout-01", "form-layout-02", "form-layout-03", "form-layout-04", "form-layout-05",
        ]),
        ("onboarding", "Onboarding", "Getting-started checklists, setup steppers and progress timelines.",
        [
            "onboarding-01", "onboarding-02", "onboarding-03", "onboarding-04", "onboarding-05",
            "onboarding-06", "onboarding-07",
        ]),
        ("theme-previews", "Theme Previews", "The UI-elements, commerce and chat previews used by the theme gallery.",
        [
            "preview", "preview-02", "preview-03",
        ]),
    ];
    /// <summary>The block groups, built once from the order above plus the registry.</summary>
    public static readonly IReadOnlyList<BlockGroup> BlockGroups = BuildBlockGroups();

    /// <summary>
    /// The logic groups of the components catalogue, in the order the sidebar and the index show
    /// them. Every ported component belongs to one group; anything the order misses still shows up
    /// in the fallback "More" group, so a new port is never hidden.
    /// </summary>
    private static readonly (string Slug, string Name, string Description, string[] Slugs)[] ComponentGroupOrder =
    [
        ("layout", "Layout", "Page structure: cards, disclosure, spacing and the sidebar shell.",
        [
            "accordion", "aspect-ratio", "card", "collapsible", "item", "resizable", "scroll-area", "separator",
            "sidebar",
        ]),
        ("inputs", "Inputs & Forms", "Buttons, fields, pickers and everything else a form needs.",
        [
            "button", "button-group", "cascader", "checkbox", "color-picker", "combobox", "credit-card-input",
            "emoji-picker", "field", "file-upload", "input", "input-group", "input-otp", "label", "mention",
            "native-select", "number-field", "phone-input", "questionnaire", "radio-group", "rating", "select",
            "signature-pad", "slider", "switch", "textarea", "toggle", "toggle-group", "virtual-keyboard",
            "voice-input", "voice-picker",
        ]),
        ("navigation", "Navigation", "Moving between pages and views: menus, tabs, breadcrumbs and pagination.",
        [
            "breadcrumb", "dock", "menubar", "navigation-menu", "pagination", "scroll-spy", "stepper", "tabs",
        ]),
        ("overlays", "Overlays & Dialogs", "Content layered over the page: dialogs, menus, popovers and tours.",
        [
            "action-bar", "alert-dialog", "command", "context-menu", "dialog", "drawer", "dropdown-menu",
            "hover-card", "popover", "sheet", "tour", "tooltip",
        ]),
        ("feedback", "Feedback & Status", "Telling the user what happened: alerts, progress, loading and empty states.",
        [
            "alert", "empty", "live-region", "progress", "skeleton", "sonner", "spinner", "toast",
        ]),
        ("data-display", "Data Display", "Read-only content: avatars, badges, charts, code and documents.",
        [
            "avatar", "badge", "chart", "code-block", "contribution-graph", "kbd", "markdown", "pdf-document",
            "timeline",
        ]),
        ("data-grids", "Data Grids & Boards", "Tables, boards and hierarchical data with editing and drag-and-drop.",
        [
            "data-table", "gantt", "kanban", "pivot-table", "sortable", "spreadsheet", "table", "tree",
        ]),
        ("date-time", "Date & Time", "Calendars, pickers, durations and relative timestamps.",
        [
            "calendar", "date-picker", "duration-picker", "event-calendar", "relative-time", "time-picker",
        ]),
        ("editors", "Editors", "Rich text, Markdown and structured query editing.",
        [
            "markdown-editor", "query-builder", "rich-text-editor",
        ]),
        ("media", "Media", "Images, audio, video, barcodes and transcripts.",
        [
            "barcode", "carousel", "compare-slider", "cropper", "live-waveform", "media-player",
            "transcript-viewer",
        ]),
        ("chat", "Chat & AI", "Conversation surfaces: messages, attachments, composers and agent traces.",
        [
            "attachment", "bubble", "marker", "message", "message-scroller", "prompt-input", "response-stream",
            "trace",
        ]),
        ("effects", "Effects & Motion", "Decorative animation: marquees, confetti, text motion and backgrounds.",
        [
            "background-pattern", "confetti", "marquee", "number-ticker", "text-animate",
        ]),
        ("utilities", "Utilities", "Cross-cutting services and text styles rather than visual components.",
        [
            "direction", "icons", "theme-service", "typography", "validation",
        ]),
    ];

    /// <summary>The component groups, built once from the order above plus the catalogue.</summary>
    public static readonly IReadOnlyList<DocGroup> ComponentGroups = BuildComponentGroups();

    /// <summary>The chart gallery examples, in the upstream `charts.tsx` order per type.</summary>
    public static readonly IReadOnlyList<ChartEntry> Charts =
    [
        new("chart-area-interactive", "Area Interactive", "area", true, "ChartAreaInteractive"),
        new("chart-area-default", "Area Default", "area", false, "ChartAreaDefault"),
        new("chart-area-linear", "Area Linear", "area", false, "ChartAreaLinear"),
        new("chart-area-step", "Area Step", "area", false, "ChartAreaStep"),
        new("chart-area-legend", "Area Legend", "area", false, "ChartAreaLegend"),
        new("chart-area-stacked", "Area Stacked", "area", false, "ChartAreaStacked"),
        new("chart-area-stacked-expand", "Area Stacked Expand", "area", false, "ChartAreaStackedExpand"),
        new("chart-area-icons", "Area Icons", "area", false, "ChartAreaIcons"),
        new("chart-area-gradient", "Area Gradient", "area", false, "ChartAreaGradient"),
        new("chart-area-axes", "Area Axes", "area", false, "ChartAreaAxes"),
        new("chart-bar-interactive", "Bar Interactive", "bar", true, "ChartBarInteractive"),
        new("chart-bar-default", "Bar Default", "bar", false, "ChartBarDefault"),
        new("chart-bar-horizontal", "Bar Horizontal", "bar", false, "ChartBarHorizontal"),
        new("chart-bar-multiple", "Bar Multiple", "bar", false, "ChartBarMultiple"),
        new("chart-bar-stacked", "Bar Stacked", "bar", false, "ChartBarStacked"),
        new("chart-bar-label", "Bar Label", "bar", false, "ChartBarLabel"),
        new("chart-bar-label-custom", "Bar Label Custom", "bar", false, "ChartBarLabelCustom"),
        new("chart-bar-mixed", "Bar Mixed", "bar", false, "ChartBarMixed"),
        new("chart-bar-active", "Bar Active", "bar", false, "ChartBarActive"),
        new("chart-bar-negative", "Bar Negative", "bar", false, "ChartBarNegative"),
        new("chart-line-interactive", "Line Interactive", "line", true, "ChartLineInteractive"),
        new("chart-line-default", "Line Default", "line", false, "ChartLineDefault"),
        new("chart-line-linear", "Line Linear", "line", false, "ChartLineLinear"),
        new("chart-line-step", "Line Step", "line", false, "ChartLineStep"),
        new("chart-line-multiple", "Line Multiple", "line", false, "ChartLineMultiple"),
        new("chart-line-dots", "Line Dots", "line", false, "ChartLineDots"),
        new("chart-line-dots-custom", "Line Dots Custom", "line", false, "ChartLineDotsCustom"),
        new("chart-line-dots-colors", "Line Dots Colors", "line", false, "ChartLineDotsColors"),
        new("chart-line-label", "Line Label", "line", false, "ChartLineLabel"),
        new("chart-line-label-custom", "Line Label Custom", "line", false, "ChartLineLabelCustom"),
        new("chart-pie-simple", "Pie Simple", "pie", false, "ChartPieSimple"),
        new("chart-pie-separator-none", "Pie Separator None", "pie", false, "ChartPieSeparatorNone"),
        new("chart-pie-label", "Pie Label", "pie", false, "ChartPieLabel"),
        new("chart-pie-label-custom", "Pie Label Custom", "pie", false, "ChartPieLabelCustom"),
        new("chart-pie-label-list", "Pie Label List", "pie", false, "ChartPieLabelList"),
        new("chart-pie-legend", "Pie Legend", "pie", false, "ChartPieLegend"),
        new("chart-pie-donut", "Pie Donut", "pie", false, "ChartPieDonut"),
        new("chart-pie-donut-active", "Pie Donut Active", "pie", false, "ChartPieDonutActive"),
        new("chart-pie-donut-text", "Pie Donut Text", "pie", false, "ChartPieDonutText"),
        new("chart-pie-stacked", "Pie Stacked", "pie", false, "ChartPieStacked"),
        new("chart-pie-interactive", "Pie Interactive", "pie", false, "ChartPieInteractive"),
        new("chart-radar-default", "Radar Default", "radar", false, "ChartRadarDefault"),
        new("chart-radar-dots", "Radar Dots", "radar", false, "ChartRadarDots"),
        new("chart-radar-lines-only", "Radar Lines Only", "radar", false, "ChartRadarLinesOnly"),
        new("chart-radar-label-custom", "Radar Label Custom", "radar", false, "ChartRadarLabelCustom"),
        new("chart-radar-grid-custom", "Radar Grid Custom", "radar", false, "ChartRadarGridCustom"),
        new("chart-radar-grid-none", "Radar Grid None", "radar", false, "ChartRadarGridNone"),
        new("chart-radar-grid-circle", "Radar Grid Circle", "radar", false, "ChartRadarGridCircle"),
        new("chart-radar-grid-circle-no-lines", "Radar Grid Circle No Lines", "radar", false, "ChartRadarGridCircleNoLines"),
        new("chart-radar-grid-circle-fill", "Radar Grid Circle Fill", "radar", false, "ChartRadarGridCircleFill"),
        new("chart-radar-grid-fill", "Radar Grid Fill", "radar", false, "ChartRadarGridFill"),
        new("chart-radar-multiple", "Radar Multiple", "radar", false, "ChartRadarMultiple"),
        new("chart-radar-legend", "Radar Legend", "radar", false, "ChartRadarLegend"),
        new("chart-radar-icons", "Radar Icons", "radar", false, "ChartRadarIcons"),
        new("chart-radar-radius", "Radar Radius", "radar", false, "ChartRadarRadius"),
        new("chart-radial-simple", "Radial Simple", "radial", false, "ChartRadialSimple"),
        new("chart-radial-label", "Radial Label", "radial", false, "ChartRadialLabel"),
        new("chart-radial-grid", "Radial Grid", "radial", false, "ChartRadialGrid"),
        new("chart-radial-text", "Radial Text", "radial", false, "ChartRadialText"),
        new("chart-radial-shape", "Radial Shape", "radial", false, "ChartRadialShape"),
        new("chart-radial-stacked", "Radial Stacked", "radial", false, "ChartRadialStacked"),
        new("chart-tooltip-default", "Tooltip Default", "tooltip", false, "ChartTooltipDefault"),
        new("chart-tooltip-indicator-line", "Tooltip Indicator Line", "tooltip", false, "ChartTooltipIndicatorLine"),
        new("chart-tooltip-indicator-none", "Tooltip Indicator None", "tooltip", false, "ChartTooltipIndicatorNone"),
        new("chart-tooltip-label-custom", "Tooltip Label Custom", "tooltip", false, "ChartTooltipLabelCustom"),
        new("chart-tooltip-label-formatter", "Tooltip Label Formatter", "tooltip", false, "ChartTooltipLabelFormatter"),
        new("chart-tooltip-label-none", "Tooltip Label None", "tooltip", false, "ChartTooltipLabelNone"),
        new("chart-tooltip-formatter", "Tooltip Formatter", "tooltip", false, "ChartTooltipFormatter"),
        new("chart-tooltip-icons", "Tooltip Icons", "tooltip", false, "ChartTooltipIcons"),
        new("chart-tooltip-advanced", "Tooltip Advanced", "tooltip", false, "ChartTooltipAdvanced"),
    ];

    /// <summary>The chart-gallery type tabs, in the upstream `charts.tsx` order.</summary>
    public static readonly IReadOnlyList<(string Slug, string Name)> ChartTypes =
    [
        ("area", "Area"),
        ("bar", "Bar"),
        ("line", "Line"),
        ("pie", "Pie"),
        ("radar", "Radar"),
        ("radial", "Radial"),
        ("tooltip", "Tooltips"),
    ];

    /// <summary>
    /// The glyph graphs ported from mdxcn. Only ported entries are listed, so the sidebar never
    /// links to a page that does not exist.
    /// </summary>
    public static readonly IReadOnlyList<GraphEntry> Graphs =
    [
        new("spark", "Spark", "A one-line sparkline scaled to its maximum."),
        new("heatmap", "Heatmap", "A labelled grid of cells shaded by intensity."),
        new("waterfall", "Waterfall", "Running totals as start, in, out and end segments."),
        new("funnel", "Funnel", "Stage widths scaled to the first step."),
        new("waffle", "Waffle", "A percentage as a grid of filled cells."),
        new("slope", "Slope", "A before-and-after comparison for each row."),
        new("uptime", "Uptime", "Days of status as a strip, with an uptime percentage."),
        new("diff", "Diff", "Added, removed and kept lines with a totals rule."),
        new("invoice", "Invoice", "A document-style invoice with parties, line items and totals."),
        new("bars", "Bars", "Two miniature column charts compared across an arrow."),
        new("stack", "Stack", "One track per row, sliced between its segments."),
        new("compare", "Compare", "A feature comparison table across options."),
        new("matrix", "Matrix", "A ruled numeric matrix, optionally focused on one row."),
        new("plot", "Plot", "A line or area plot on a fixed character grid."),
        new("rank", "Rank", "A ranked bar list inside brackets."),
        new("score", "Score", "Ratings as full, half and empty dots."),
        new("kpi", "KPI", "A big number, its label and a sparkline."),
        new("stat", "Stat", "A row of large numbers with labels."),
        new("meter", "Meter", "A bracketed progress track with a percentage."),
        new("bullet", "Bullet", "A value bar with a target tick, inside brackets."),
        new("cells", "Cells", "Labelled bitmaps drawn one glyph per cell."),
        new("check", "Check", "A checklist with boxes and nested sub-tasks."),
        new("activity", "Activity", "A GitHub-style contribution calendar."),
        new("calendar", "Calendar", "A month grid with marked and today days."),
        new("timeline", "Timeline", "Dated events connected by a vertical rule."),
        new("gantt", "Gantt", "Bars positioned on a character timeline."),
        new("tree", "Tree", "A folder tree drawn with box-drawing branches."),
        new("flow", "Flow", "Rows of nodes joined by dashed arrows."),
        new("table", "Table", "A ruled table with a footer total."),
        new("sheet", "Sheet", "A ruled table split into titled sections."),
        new("spec", "Spec", "A definition list of label/value pairs."),
        new("board", "Board", "Up to four columns of work items."),
        new("countdown", "Countdown", "A ticking countdown to an instant."),
        new("timer", "Timer", "Elapsed time, time ago, or a local clock."),
    ];

    public static IEnumerable<ChartEntry> ChartsOf(string? type) =>
        Charts.Where(entry => string.Equals(entry.Type, type, StringComparison.OrdinalIgnoreCase));

    public static ChartEntry? FindChart(string? slug) =>
        Charts.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static GraphEntry? FindGraph(string? slug) =>
        Graphs.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static bool IsChartType(string? slug) =>
        ChartTypes.Any(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static DocEntry? Find(string? slug) =>
        Components.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    public static DocEntry? FindAiElement(string? slug) =>
        AiElements.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A guide by slug. The utils routes pass the bare utility name (<c>scroll-fade</c>), so the
    /// lookup falls back to the <c>utils/</c> prefix used by the catalogue.
    /// </summary>
    public static DocEntry? FindGuide(string? slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
        {
            return Guides[0];
        }

        var match = Guides.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));
        return match ?? Guides.FirstOrDefault(entry =>
            string.Equals(entry.Slug, $"utils/{slug}", StringComparison.OrdinalIgnoreCase));
    }

    public static BlockEntry? FindBlock(string? slug) =>
        Blocks.FirstOrDefault(entry => string.Equals(entry.Slug, slug, StringComparison.OrdinalIgnoreCase));

    /// <summary>A block group by its route slug (<c>/blocks/sidebar</c>); <c>null</c> for a block page.</summary>
    public static BlockGroup? FindBlockGroup(string? slug) =>
        BlockGroups.FirstOrDefault(group => string.Equals(group.Slug, slug, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Filters the component groups by a free-text query. A group is dropped when none of its
    /// entries match, and every remaining group is narrowed to its matches, so the index can render
    /// the search result with the same grouping as the full list.
    /// </summary>
    public static IReadOnlyList<DocGroup> SearchComponents(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return ComponentGroups;
        }

        return ComponentGroups
            .Select(group => group with
            {
                Entries = group.Entries.Where(entry => Matches(query, entry.Name, entry.Description)).ToList(),
            })
            .Where(group => group.Entries.Count > 0)
            .ToList();
    }

    /// <summary>Filters the block groups by a free-text query, the same way the components are filtered.</summary>
    public static IReadOnlyList<BlockGroup> SearchBlocks(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return BlockGroups;
        }

        return BlockGroups
            .Select(group => group with
            {
                Entries = group.Entries.Where(entry => Matches(query, entry.Name, entry.Description)).ToList(),
            })
            .Where(group => group.Entries.Count > 0)
            .ToList();
    }

    private static bool Matches(string query, string name, string description) =>
        name.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase)
        || description.Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);

    private static IReadOnlyList<DocGroup> BuildComponentGroups()
    {
        var bySlug = Components.ToDictionary(entry => entry.Slug, StringComparer.OrdinalIgnoreCase);
        var grouped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = new List<DocGroup>();

        foreach (var (slug, name, description, slugs) in ComponentGroupOrder)
        {
            var entries = slugs
                .Where(slug => grouped.Add(slug) && bySlug.ContainsKey(slug))
                .Select(slug => bySlug[slug])
                .ToList();
            if (entries.Count > 0)
            {
                groups.Add(new DocGroup(slug, name, description, entries));
            }
        }

        // Never hide a component because its slug was not added to the order above.
        var rest = Components.Where(entry => grouped.Add(entry.Slug)).ToList();
        if (rest.Count > 0)
        {
            groups.Add(new DocGroup("more", "More", "Components that do not have a group yet.", rest));
        }

        return groups;
    }

    private static IReadOnlyList<BlockGroup> BuildBlockGroups()
    {
        var bySlug = Blocks.ToDictionary(entry => entry.Slug, StringComparer.OrdinalIgnoreCase);
        var grouped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var groups = new List<BlockGroup>();

        foreach (var (slug, name, description, slugs) in BlockGroupOrder)
        {
            var entries = slugs
                .Where(blockSlug => grouped.Add(blockSlug) && bySlug.ContainsKey(blockSlug))
                .Select(blockSlug => bySlug[blockSlug])
                .ToList();
            if (entries.Count > 0)
            {
                groups.Add(new BlockGroup(slug, name, description, entries));
            }
        }

        var rest = Blocks.Where(entry => grouped.Add(entry.Slug)).ToList();
        if (rest.Count > 0)
        {
            groups.Add(new BlockGroup("more", "More", "Blocks that do not have a group yet.", rest));
        }

        return groups;
    }
}
