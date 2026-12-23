using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>MarkdownEditor</c>: a Markdown source textarea with a formatting toolbar and
/// a live preview rendered by <see cref="Markdown"/> (Markdig).
/// </summary>
/// <remarks>
/// <para>
/// The component follows Radzen's <c>RadzenMarkdownEditor</c> command set and toolbar grouping, but
/// keeps the browser out of the document model: every command is a pure string transformation in
/// <see cref="MarkdownTextEditing"/>. <c>dp-markdown-editor.js</c> only reads and restores the
/// textarea selection and applies one replace through <c>document.execCommand("insertText")</c>, so
/// the browser's native undo stack survives a toolbar click. The textarea value is deliberately not
/// re-rendered after a user edit for the same reason; only an externally changed
/// <see cref="Value"/> rewrites it.
/// </para>
/// <para>
/// <see cref="ViewMode"/> controls the source/preview layout (<c>Edit</c>, <c>Split</c>,
/// <c>Preview</c>), <see cref="PreviewOnly"/> locks it to the preview, and <see cref="ShowPreview"/>
/// removes the preview and its switches entirely. <see cref="Sanitize"/> is forwarded to the
/// Markdig pipeline, so raw HTML stays escaped and hazardous URLs are dropped by default. The
/// toolbar's Undo/Redo buttons and the native <c>Ctrl+Z</c>/<c>Ctrl+Y</c> operate on the browser's
/// own textarea history, not on a private command stack. The value participates in an
/// <c>EditForm</c> when <see cref="ValueExpression"/> is supplied.
/// </para>
/// </remarks>
public partial class MarkdownEditor : ShadcnComponent, IDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-markdown-editor.js";

    private ElementReference _input;
    private IJSObjectReference? _module;
    private string? _renderText;
    private string? _lastValue;
    private MarkdownEditorViewMode _view = MarkdownEditorViewMode.Edit;
    private MarkdownEditorViewMode _lastViewParameter = MarkdownEditorViewMode.Edit;
    private int _selectionStart;
    private int _selectionEnd;
    private string? _linkUrl;
    private string? _linkText;
    private string? _imageUrl;
    private string? _imageAlt;
    private bool _linkOpen;
    private bool _imageOpen;
    private bool _bound;
    private bool _disposed;

    /// <summary>Injected JS runtime used by <c>dp-markdown-editor.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The Markdown source; <c>null</c> and the empty string are both "empty".</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the new Markdown source after typing, a toolbar command or a public setter.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the editor is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Placeholder shown while the source is empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Renders the source read-only: the text stays visible, the toolbar is disabled and no JS module is imported.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Disables the editor entirely (no typing, no toolbar commands, no module import).</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>The editing area height as a CSS length, <c>240px</c> by default; <c>null</c> grows with the content.</summary>
    [Parameter]
    public string? Height { get; set; } = "240px";

    /// <summary>Shows the formatting toolbar; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowToolbar { get; set; } = true;

    /// <summary>Shows the preview and the Edit/Split/Preview switches; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowPreview { get; set; } = true;

    /// <summary>Two-way bound source/preview layout. Ignored when <see cref="ShowPreview"/> is off.</summary>
    [Parameter]
    public MarkdownEditorViewMode ViewMode { get; set; } = MarkdownEditorViewMode.Edit;

    /// <summary>Raised when the user switches the layout with the toolbar buttons.</summary>
    [Parameter]
    public EventCallback<MarkdownEditorViewMode> ViewModeChanged { get; set; }

    /// <summary>Locks the component to the rendered preview and hides the toolbar.</summary>
    [Parameter]
    public bool PreviewOnly { get; set; }

    /// <summary>Accessible name of the source textarea; localizes to "Markdown editor" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Drops hazardous URLs and inline handlers from the rendered preview; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool Sanitize { get; set; } = true;

    /// <inheritdoc />
    protected override string SlotName => "markdown-editor";

    /// <summary>The last selection the component used, as offsets into <see cref="Value"/>.</summary>
    public (int Start, int End) Selection => (_selectionStart, _selectionEnd);

    /// <summary>The layout currently rendered (preview-only and hidden-preview rules applied).</summary>
    public MarkdownEditorViewMode EffectiveViewMode =>
        PreviewOnly ? MarkdownEditorViewMode.Preview : ShowPreview ? _view : MarkdownEditorViewMode.Edit;

    private string ViewModeValue => EffectiveViewMode switch
    {
        MarkdownEditorViewMode.Preview => "preview",
        MarkdownEditorViewMode.Split => "split",
        _ => "edit",
    };

    private bool CanEdit =>
        !Disabled && !ReadOnly && !PreviewOnly && EffectiveViewMode != MarkdownEditorViewMode.Preview;

    private bool CanSwitchView => !Disabled && !PreviewOnly && ShowPreview;

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Markdown editor");

    private string PreviewAriaLabel => AriaLabel is null
        ? ShadcnLocalizer.Get("Markdown preview")
        : ShadcnLocalizer.Format("Preview of {0}", AriaLabel);

    private string? Classes => MergeClass(
        "cn-markdown-editor group/markdown-editor flex w-full flex-col overflow-hidden rounded-md border border-input bg-transparent shadow-xs " +
        "transition-[color,box-shadow] focus-within:border-ring focus-within:ring-[3px] focus-within:ring-ring/50 data-[disabled=true]:opacity-50");

    private static string ToolbarClasses =>
        "cn-markdown-editor-toolbar flex w-full flex-col border-b border-input bg-muted/40";

    private static string ToolbarRowClasses =>
        "cn-markdown-editor-tools flex w-full flex-wrap items-center gap-0.5 p-1";

    private static string ToolbarFormClasses =>
        "cn-markdown-editor-form flex w-full flex-wrap items-center gap-1 border-t border-input px-1 py-1";

    private static string ToolbarInputClasses =>
        "cn-markdown-editor-input-field h-7 min-w-32 flex-1 rounded-sm border border-input bg-background px-2 text-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50";

    private static string SourceClasses =>
        "cn-markdown-editor-textarea h-full min-h-40 w-full flex-1 resize-none bg-transparent px-3 py-2 font-mono text-sm leading-relaxed " +
        "outline-none placeholder:text-muted-foreground focus-visible:ring-[3px] focus-visible:ring-ring/50 " +
        "disabled:cursor-not-allowed disabled:opacity-50";

    private string? BodyClasses
    {
        get
        {
            var columns = EffectiveViewMode == MarkdownEditorViewMode.Split
                ? "grid-cols-1 md:grid-cols-2"
                : "grid-cols-1";

            return Cx(
                "cn-markdown-editor-body grid min-h-0 w-full flex-1",
                columns,
                "transition-all duration-200");
        }
    }

    private string? BodyStyle =>
        string.IsNullOrWhiteSpace(Height) ? null : $"height: {Height.Trim()}";

    private string? PreviewClasses => Cx(
        "cn-markdown-editor-preview min-h-0 min-w-0 overflow-y-auto px-3 py-2 transition-opacity duration-200",
        IsSplit ? "border-t border-border" : null);

    private bool IsSplit => EffectiveViewMode == MarkdownEditorViewMode.Split;

    private bool ShowSource => EffectiveViewMode != MarkdownEditorViewMode.Preview;

    private bool ShowRenderedPreview => EffectiveViewMode != MarkdownEditorViewMode.Edit;

    private string ViewPressed(MarkdownEditorViewMode mode) =>
        EffectiveViewMode == mode ? "true" : "false";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _view = ViewMode;
        _lastViewParameter = ViewMode;
        _renderText = Value;
        _lastValue = Value;
        _selectionStart = _selectionEnd = Value?.Length ?? 0;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (_lastViewParameter != ViewMode)
        {
            var wasSource = ShowSource;
            _lastViewParameter = ViewMode;
            _view = ViewMode;
            if (!wasSource && ShowSource)
            {
                _renderText = Value;
            }
        }

        // Only an externally changed value rewrites the textarea. A user edit already lives in the
        // DOM, and re-rendering it would reset the browser's undo stack.
        if (!string.Equals(Value, _lastValue, StringComparison.Ordinal))
        {
            _lastValue = Value;
            _renderText = Value;
            _selectionStart = _selectionEnd = Value?.Length ?? 0;
        }

        if (!CanEdit)
        {
            _linkOpen = false;
            _imageOpen = false;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!ShowSource)
        {
            // The textarea is gone; a later switch back renders a new element, which must be bound
            // again before a toolbar command can read its selection.
            _bound = false;
            return;
        }

        if (_bound || Disabled || ReadOnly)
        {
            return;
        }

        var module = await GetModuleAsync();
        if (module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(module, "bindEditor", _input);
            _bound = true;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Replaces the source, raises <see cref="ValueChanged"/> when it differs and moves the caret to the end.</summary>
    /// <param name="value">The new Markdown source; <see langword="null"/> clears the editor.</param>
    /// <returns>A task that completes when the value was reported.</returns>
    public async Task SetValueAsync(string? value)
    {
        if (_disposed)
        {
            return;
        }

        var changed = !string.Equals(Value, value, StringComparison.Ordinal);
        Value = value;
        _lastValue = value;
        _renderText = value;
        _selectionStart = _selectionEnd = value?.Length ?? 0;

        if (changed)
        {
            await ValueChanged.InvokeAsync(value);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Selects a range in the Markdown source and focuses the textarea.</summary>
    /// <param name="start">The selection start; clamped to the source length.</param>
    /// <param name="end">The selection end; clamped to the source length.</param>
    /// <returns>A task that completes when the selection was applied.</returns>
    public async Task SelectAsync(int start, int end)
    {
        if (_disposed)
        {
            return;
        }

        var length = Value?.Length ?? 0;
        var from = Math.Clamp(start, 0, length);
        var to = Math.Clamp(end, 0, length);
        if (from > to)
        {
            (from, to) = (to, from);
        }

        _selectionStart = from;
        _selectionEnd = to;

        var module = await GetModuleAsync();
        if (module is null)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(module, "setSelection", _input, from, to);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>Focuses the source textarea.</summary>
    /// <returns>A task that completes when the focus call was issued.</returns>
    public async Task FocusAsync()
    {
        if (_disposed || !ShowSource)
        {
            return;
        }

        var module = await GetModuleAsync();
        if (module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(module, "focusEditor", _input);
                return;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        try
        {
            await _input.FocusAsync();
        }
        catch (Exception exception) when (exception is InvalidOperationException or JSException or JSDisconnectedException or ObjectDisposedException)
        {
            // Focus is best-effort: a prerendered or disconnected circuit must not fail the caller.
        }
    }

    /// <summary>
    /// Executes a <see cref="MarkdownEditorCommands"/> command on the current selection.
    /// </summary>
    /// <param name="command">The command name.</param>
    /// <param name="value">The URL for <see cref="MarkdownEditorCommands.Link"/> or <see cref="MarkdownEditorCommands.Image"/>.</param>
    /// <param name="label">The link text or image alt text when the selection is empty.</param>
    /// <returns>A task that completes when the edit was applied and reported.</returns>
    public async Task ExecuteCommandAsync(string command, string? value = null, string? label = null)
    {
        if (_disposed || !CanEdit || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        if (command is MarkdownEditorCommands.Undo or MarkdownEditorCommands.Redo)
        {
            await RunHistoryAsync(command);
            return;
        }

        var (start, end) = await ResolveSelectionAsync();
        var result = MarkdownTextEditing.Apply(Value, start, end, command, value, label);
        await CommitEditAsync(result);
    }

    private async Task CommitEditAsync(MarkdownEditResult result)
    {
        var changed = !string.Equals(Value, result.Text, StringComparison.Ordinal);
        var applied = await TryApplyToDomAsync(result);

        Value = result.Text;
        _lastValue = result.Text;
        _selectionStart = result.SelectionStart;
        _selectionEnd = result.SelectionEnd;

        if (!applied)
        {
            // No JS (prerender or a test without a browser): the render is the only way the new
            // value reaches the textarea.
            _renderText = result.Text;
        }

        if (changed)
        {
            await ValueChanged.InvokeAsync(Value);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task RunHistoryAsync(string command)
    {
        var module = await GetModuleAsync();
        if (module is null)
        {
            return;
        }

        string? text;
        try
        {
            text = await module.InvokeAsync<string?>(
                command == MarkdownEditorCommands.Undo ? "undo" : "redo",
                _input);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return;
        }

        if (text is null || string.Equals(text, Value, StringComparison.Ordinal))
        {
            return;
        }

        Value = text;
        _lastValue = text;
        _selectionStart = _selectionEnd = text.Length;
        await ValueChanged.InvokeAsync(text);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await InvokeAsync(StateHasChanged);
    }

    private async Task<(int Start, int End)> ResolveSelectionAsync()
    {
        var length = Value?.Length ?? 0;
        var module = await GetModuleAsync();
        if (module is not null)
        {
            try
            {
                var range = await module.InvokeAsync<int[]?>("getSelection", _input);
                if (range is { Length: 2 })
                {
                    _selectionStart = Math.Clamp(range[0], 0, length);
                    _selectionEnd = Math.Clamp(range[1], 0, length);
                }
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }

        var start = Math.Clamp(_selectionStart, 0, length);
        var end = Math.Clamp(_selectionEnd, 0, length);
        return start <= end ? (start, end) : (end, start);
    }

    private async Task<bool> TryApplyToDomAsync(MarkdownEditResult result)
    {
        var module = await GetModuleAsync();
        if (module is null)
        {
            return false;
        }

        try
        {
            return await module.InvokeAsync<bool>(
                "applyValue",
                _input,
                result.Text,
                result.SelectionStart,
                result.SelectionEnd);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return false;
        }
    }

    private async Task<IJSObjectReference?> GetModuleAsync()
    {
        if (_module is not null)
        {
            return _module;
        }

        try
        {
            _module = await ShadcnJs.ImportAsync(Js, ModulePath);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _module = null;
        }

        return _module;
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        var next = args.Value?.ToString();
        if (string.Equals(Value, next, StringComparison.Ordinal))
        {
            return;
        }

        Value = next;
        _lastValue = next;
        _selectionStart = _selectionEnd = next?.Length ?? 0;
        await ValueChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (!CanEdit || !(args.CtrlKey || args.MetaKey) || string.IsNullOrEmpty(args.Key))
        {
            return;
        }

        switch (args.Key.ToLowerInvariant())
        {
            case "b":
                await ExecuteCommandAsync(MarkdownEditorCommands.Bold);
                break;
            case "i":
                await ExecuteCommandAsync(MarkdownEditorCommands.Italic);
                break;
            case "k":
                await ToggleLinkAsync();
                break;
        }
    }

    private Task SwitchViewAsync(MarkdownEditorViewMode mode)
    {
        if (!CanSwitchView || !ShowPreview)
        {
            return Task.CompletedTask;
        }

        var wasSource = ShowSource;
        _view = mode;
        _linkOpen = false;
        _imageOpen = false;
        if (!wasSource && ShowSource)
        {
            // The textarea was unmounted while the preview was shown, so the element that comes
            // back is new and starts from `_renderText`; it must carry the latest text, not the
            // value the editor was created with.
            _renderText = Value;
        }

        return ViewModeChanged.InvokeAsync(mode);
    }

    private Task BoldAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Bold);

    private Task ItalicAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Italic);

    private Task StrikeAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Strikethrough);

    private Task Heading1Async() => ExecuteCommandAsync(MarkdownEditorCommands.Heading1);

    private Task Heading2Async() => ExecuteCommandAsync(MarkdownEditorCommands.Heading2);

    private Task Heading3Async() => ExecuteCommandAsync(MarkdownEditorCommands.Heading3);

    private Task QuoteAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Quote);

    private Task CodeAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Code);

    private Task CodeBlockAsync() => ExecuteCommandAsync(MarkdownEditorCommands.CodeBlock);

    private Task BulletListAsync() => ExecuteCommandAsync(MarkdownEditorCommands.UnorderedList);

    private Task NumberedListAsync() => ExecuteCommandAsync(MarkdownEditorCommands.OrderedList);

    private Task TaskListAsync() => ExecuteCommandAsync(MarkdownEditorCommands.TaskList);

    private Task TableAsync() => ExecuteCommandAsync(MarkdownEditorCommands.InsertTable);

    private Task RuleAsync() => ExecuteCommandAsync(MarkdownEditorCommands.HorizontalRule);

    private Task RemoveFormatAsync() => ExecuteCommandAsync(MarkdownEditorCommands.RemoveFormat);

    private Task UndoAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Undo);

    private Task RedoAsync() => ExecuteCommandAsync(MarkdownEditorCommands.Redo);

    private Task ToggleLinkAsync()
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        _linkOpen = !_linkOpen;
        _imageOpen = false;
        return InvokeAsync(StateHasChanged);
    }

    private Task ToggleImageAsync()
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        _imageOpen = !_imageOpen;
        _linkOpen = false;
        return InvokeAsync(StateHasChanged);
    }

    private void CloseForms()
    {
        _linkOpen = false;
        _imageOpen = false;
    }

    private async Task ApplyLinkAsync()
    {
        var url = NormalizeUrl(_linkUrl);
        if (url is null)
        {
            return;
        }

        await ExecuteCommandAsync(MarkdownEditorCommands.Link, url, _linkText);
        _linkOpen = false;
        await InvokeAsync(StateHasChanged);
    }

    private async Task ApplyImageAsync()
    {
        var url = NormalizeUrl(_imageUrl);
        if (url is null)
        {
            return;
        }

        await ExecuteCommandAsync(MarkdownEditorCommands.Image, url, _imageAlt);
        _imageOpen = false;
        await InvokeAsync(StateHasChanged);
    }

    private void HandleLinkUrl(ChangeEventArgs args) => _linkUrl = args.Value?.ToString();

    private void HandleLinkText(ChangeEventArgs args) => _linkText = args.Value?.ToString();

    private void HandleImageUrl(ChangeEventArgs args) => _imageUrl = args.Value?.ToString();

    private void HandleImageAlt(ChangeEventArgs args) => _imageAlt = args.Value?.ToString();

    private static string? NormalizeUrl(string? value)
    {
        var text = value?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        if (text.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("vbscript:", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith("tel:", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith('/') ||
            text.StartsWith('#'))
        {
            return text;
        }

        return text.Contains('.') && !text.Any(char.IsWhiteSpace) ? $"https://{text}" : null;
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        GC.SuppressFinalize(this);
    }
}
