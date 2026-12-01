using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>RichTextEditor</c> (Kibo): a contenteditable rich-text field whose bound value is
/// the editor HTML.
/// </summary>
/// <remarks>
/// <para>
/// Kibo wraps TipTap; the port deliberately does not ship an editor framework. The toolbar issues
/// <c>document.execCommand</c> commands and the table commands it never supported are manual DOM
/// edits in <c>dp-editor.js</c>. The module owns the DOM inside the content slot, saves/restores the
/// caret around every toolbar command, converts paste to plain text by default and reports a change
/// as one debounced <see cref="ValueChanged"/> call instead of one per keystroke.
/// </para>
/// <para>
/// <see cref="Value"/> is HTML, and the component treats it as trusted: it is rendered with
/// <see cref="MarkupString"/> so server-rendered markup is visible without JavaScript. The library
/// does not ship a sanitizer (no extra package); a host that accepts untrusted HTML supplies
/// <see cref="SanitizeHtml"/>, which runs on every value the editor produces before it reaches
/// <see cref="Value"/>/<see cref="ValueChanged"/>. <see cref="ToolbarExtra"/> and any other render
/// fragment are trusted the same way every Blazor fragment is.
/// </para>
/// <para>
/// <see cref="Disabled"/> skips the JS module entirely (a locked editor keeps a static render of
/// the value); <see cref="ReadOnly"/> renders the same content with the toolbar disabled. Editing
/// still integrates with <c>EditForm</c>: the field described by <see cref="ValueExpression"/> is
/// notified after <see cref="Value"/> changes, and the root carries
/// <c>aria-invalid</c>/<c>data-invalid</c> while it has validation messages. While the HTML source
/// view is open the formatting commands are inert — apply or cancel it from the source panel.
/// </para>
/// </remarks>
public partial class RichTextEditor : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-editor.js";

    private readonly EditContextValidationWatcher _validationWatcher;
    private readonly HashSet<string> _activeFormats = new(StringComparer.Ordinal);

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<RichTextEditor>? _self;
    private string? _boundSignature;
    private string? _renderHtml;
    private string? _lastDomHtml;
    private string? _lastSeenValue;
    private string? _sourceDraft;
    private string? _linkUrl;
    private string? _imageUrl;
    private bool _hasPendingExternalValue;
    private bool _needsDomSync;
    private bool _sourceMode;
    private bool _linkOpen;
    private bool _imageOpen;
    private bool _bound;
    private bool _disposed;

    /// <summary>Creates the editor and its validation-state watcher.</summary>
    public RichTextEditor()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Injected JS runtime used by <c>dp-editor.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to report edits to <c>EditForm</c>.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The editor content as HTML; <c>null</c> and the empty string are both "empty".</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Raised with the new HTML after an edit, a toolbar command or <see cref="SetHtmlAsync"/>.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for validation messages when the editor is used inside an <c>EditForm</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Placeholder shown while the content is empty.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Renders the value read-only: the content stays visible, the toolbar is disabled and no JS module is imported.</summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>Disables the editor entirely (no content editing, no module import).</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Shows the formatting toolbar; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool ShowToolbar { get; set; } = true;

    /// <summary>Adds the table buttons (insert, add/delete row and column, delete table) to the toolbar.</summary>
    [Parameter]
    public bool AllowTables { get; set; } = true;

    /// <summary>Adds the image-by-URL form to the toolbar.</summary>
    [Parameter]
    public bool AllowImages { get; set; }

    /// <summary>The content height as a CSS length, <c>240px</c> by default; <c>null</c> lets the content grow.</summary>
    [Parameter]
    public string? Height { get; set; } = "240px";

    /// <summary>Accessible name of the editing surface; localizes to "Rich text editor" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Coerces pasted clipboard content to plain text; <see langword="true"/> by default.</summary>
    [Parameter]
    public bool PasteAsPlainText { get; set; } = true;

    /// <summary>
    /// Optional consumer-supplied sanitizer for every value the editor produces. The library ships
    /// no sanitizer package: without this delegate the HTML is passed through unchanged and must be
    /// trusted.
    /// </summary>
    [Parameter]
    public Func<string?, string?>? SanitizeHtml { get; set; }

    /// <summary>Extra content appended to the toolbar (a custom command, a counter, …).</summary>
    [Parameter]
    public RenderFragment? ToolbarExtra { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "rich-text-editor";

    private bool CanEdit => !Disabled && !ReadOnly;

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Rich text editor");

    private string ToolbarLabel => ShadcnLocalizer.Get("Text formatting");

    private string? Classes => MergeClass(
        "cn-rich-text-editor group/rich-text-editor flex w-full flex-col overflow-hidden rounded-md border border-input bg-transparent shadow-xs " +
        "transition-[color,box-shadow] focus-within:border-ring focus-within:ring-[3px] focus-within:ring-ring/50 data-disabled:opacity-50");

    private static string ToolbarClasses =>
        "cn-rich-text-toolbar flex w-full flex-col border-b border-input bg-muted/40";

    private static string ToolbarRowClasses =>
        "cn-rich-text-toolbar-row flex w-full flex-wrap items-center gap-0.5 p-1";

    private static string ContentClasses =>
        "cn-rich-text-content min-h-40 w-full flex-1 overflow-y-auto px-3 py-2 text-sm leading-relaxed outline-none " +
        "focus-visible:ring-[3px] focus-visible:ring-ring/50 " +
        "empty:before:pointer-events-none empty:before:float-left empty:before:h-0 empty:before:text-muted-foreground " +
        "empty:before:content-[attr(data-placeholder)] " +
        "[&_a]:text-primary [&_a]:underline [&_blockquote]:my-2 [&_blockquote]:border-l-2 [&_blockquote]:pl-3 " +
        "[&_code]:rounded [&_code]:bg-muted [&_code]:px-1 [&_code]:py-0.5 [&_code]:font-mono " +
        "[&_h1]:mt-2 [&_h1]:mb-1 [&_h1]:text-2xl [&_h1]:font-semibold [&_h2]:mt-2 [&_h2]:mb-1 [&_h2]:text-xl [&_h2]:font-semibold " +
        "[&_img]:max-w-full [&_ol]:list-decimal [&_ol]:pl-5 [&_p]:my-1 " +
        "[&_pre]:my-2 [&_pre]:overflow-x-auto [&_pre]:rounded [&_pre]:bg-muted [&_pre]:p-2 [&_pre]:font-mono " +
        "[&_table]:my-2 [&_table]:w-full [&_table]:border-collapse [&_td]:border [&_td]:border-border [&_td]:p-1 [&_td]:align-top " +
        "[&_th]:border [&_th]:border-border [&_th]:bg-muted [&_th]:p-1 [&_th]:text-left [&_ul]:list-disc [&_ul]:pl-5";

    private static string SourcePanelClasses => "cn-rich-text-source-panel flex min-h-0 w-full flex-1 flex-col";

    private static string SourceClasses =>
        "cn-rich-text-source w-full flex-1 resize-none bg-transparent px-3 py-2 font-mono text-sm outline-none " +
        "focus-visible:ring-[3px] focus-visible:ring-ring/50";

    private static string ToolbarFormClasses =>
        "cn-rich-text-toolbar-form flex w-full flex-wrap items-center gap-1 border-t border-input px-1 py-1";

    private static string ToolbarInputClasses =>
        "cn-rich-text-toolbar-input h-7 min-w-40 flex-1 rounded-sm border border-input bg-background px-2 text-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50";

    /// <summary>The fixed content height (and its scrolling behaviour), or <c>null</c> for auto height.</summary>
    private string? ContentStyle =>
        string.IsNullOrWhiteSpace(Height) ? null : $"height: {Height.Trim()}; overflow-y: auto";

    private string? SourceStyle => ContentStyle;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _renderHtml = Value;
        _lastSeenValue = Value;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        // Before the JS module owns the DOM, the server-rendered snapshot follows Value (a
        // read-only or disabled editor is static for its whole life). After the bind the DOM
        // belongs to the user and only `setEditorHtml` may rewrite it.
        if (!_bound && !string.Equals(_renderHtml, Value, StringComparison.Ordinal))
        {
            _renderHtml = Value;
        }

        if (!CanEdit)
        {
            _linkOpen = false;
            _imageOpen = false;
        }

        if (!string.Equals(Value, _lastSeenValue, StringComparison.Ordinal))
        {
            _lastSeenValue = Value;
            if (!string.Equals(Value, _lastDomHtml, StringComparison.Ordinal))
            {
                _hasPendingExternalValue = true;
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (Disabled || ReadOnly)
        {
            // A locked editor has nothing to listen to; the static render already shows the value.
            await DetachAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            await ApplyDomSyncAsync();
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindEditor", _root, _self, new
            {
                html = Value ?? string.Empty,
                placeholder = Placeholder,
                pasteAsPlainText = PasteAsPlainText,
                readOnly = ReadOnly,
                disabled = Disabled,
            });

            _bound = true;
            _boundSignature = signature;
            _lastDomHtml = Value;
            _hasPendingExternalValue = false;
            await ApplyDomSyncAsync();
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    /// <summary>
    /// Executes an editor command (<c>bold</c>, <c>formatBlock</c>, <c>createLink</c>, <c>undo</c>,
    /// <c>insertHTML</c>, …) and reports the resulting HTML.
    /// </summary>
    /// <param name="command">A <c>document.execCommand</c> name; the table commands are the module's own.</param>
    /// <param name="value">The command argument, such as <c>&lt;h2&gt;</c> for <c>formatBlock</c>.</param>
    /// <returns>A task that completes when the command was applied and the value reported.</returns>
    public async Task ExecAsync(string command, string? value = null)
    {
        if (_disposed || !CanEdit || _sourceMode || string.IsNullOrWhiteSpace(command))
        {
            return;
        }

        var html = await InvokeHtmlAsync("execEditor", command, value);
        if (html is null)
        {
            return;
        }

        await CommitHtmlAsync(html);
    }

    /// <summary>Returns the current editor HTML (the source-mode draft while the source view is open).</summary>
    /// <returns>The HTML; never <see langword="null"/>.</returns>
    public async Task<string> GetHtmlAsync()
    {
        if (_disposed)
        {
            return Value ?? string.Empty;
        }

        if (_sourceMode)
        {
            return _sourceDraft ?? Value ?? string.Empty;
        }

        var html = await InvokeHtmlAsync("getEditorHtml");
        return html ?? Value ?? string.Empty;
    }

    /// <summary>Replaces the editor HTML and raises <see cref="ValueChanged"/> when it differs.</summary>
    /// <param name="html">The new HTML; <see langword="null"/> clears the editor.</param>
    /// <returns>A task that completes when the value was reported.</returns>
    public async Task SetHtmlAsync(string? html)
    {
        if (_disposed)
        {
            return;
        }

        var next = Sanitize(html);
        var changed = !string.Equals(Value, next, StringComparison.Ordinal);

        Value = next;
        _lastSeenValue = next;
        _hasPendingExternalValue = false;

        if (_sourceMode)
        {
            _sourceDraft = next;
        }

        if (_bound && _module is not null && !_sourceMode)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "setEditorHtml", _root, next ?? string.Empty);
                _lastDomHtml = next;
                _needsDomSync = false;
            }
            catch (Exception exception) when (IsInteropFailure(exception))
            {
            }
        }
        else
        {
            _needsDomSync = true;

            // No module (prerender or an unavailable JS runtime): the rendered snapshot is the only
            // way the new value can reach the DOM.
            if (!_bound)
            {
                _renderHtml = next;
            }
        }

        if (changed)
        {
            await ValueChanged.InvokeAsync(next);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Focuses the editing surface and restores the caret.</summary>
    /// <returns>A task that completes when the focus call was issued.</returns>
    public async Task FocusAsync()
    {
        if (_disposed || _sourceMode || _module is null || !_bound)
        {
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "focusEditor", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    /// <summary>The module's change entry point: one debounced call per edit burst.</summary>
    /// <param name="html">The editor HTML.</param>
    /// <returns>A task that completes when the value was reported.</returns>
    [JSInvokable]
    public Task OnContentChangedAsync(string? html) => CommitHtmlAsync(html);

    /// <summary>The module's selection entry point, used only for the toolbar's pressed state.</summary>
    /// <param name="formats">A comma-separated list of active formats (<c>bold</c>, <c>h1</c>, …).</param>
    /// <returns>A task that completes when the toolbar was refreshed.</returns>
    [JSInvokable]
    public async Task OnSelectionChangedAsync(string? formats)
    {
        if (_disposed)
        {
            return;
        }

        var active = new HashSet<string>(
            (formats ?? string.Empty).Split(
                ',',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
            StringComparer.Ordinal);

        if (active.SetEquals(_activeFormats))
        {
            return;
        }

        _activeFormats.Clear();
        foreach (var format in active)
        {
            _activeFormats.Add(format);
        }

        await InvokeAsync(StateHasChanged);
    }

    private string Active(string format) => _activeFormats.Contains(format) ? "true" : "false";

    private Task BoldAsync() => ExecAsync("bold");

    private Task ItalicAsync() => ExecAsync("italic");

    private Task UnderlineAsync() => ExecAsync("underline");

    private Task StrikeAsync() => ExecAsync("strikeThrough");

    private Task Heading1Async() => ExecAsync("formatBlock", "<h1>");

    private Task Heading2Async() => ExecAsync("formatBlock", "<h2>");

    private Task BulletListAsync() => ExecAsync("insertUnorderedList");

    private Task NumberedListAsync() => ExecAsync("insertOrderedList");

    private Task BlockquoteAsync() => ExecAsync("formatBlock", "<blockquote>");

    private Task CodeAsync() => ExecAsync("formatBlock", "<pre>");

    private Task UndoAsync() => ExecAsync("undo");

    private Task RedoAsync() => ExecAsync("redo");

    private Task RemoveFormatAsync() => ExecAsync("removeFormat");

    private Task InsertTableAsync() => TableCommandAsync("insertTable");

    private Task AddRowAsync() => TableCommandAsync("addRowAfter");

    private Task AddColumnAsync() => TableCommandAsync("addColumnAfter");

    private Task DeleteRowAsync() => TableCommandAsync("deleteRow");

    private Task DeleteColumnAsync() => TableCommandAsync("deleteColumn");

    private Task DeleteTableAsync() => TableCommandAsync("deleteTable");

    private async Task TableCommandAsync(string operation)
    {
        if (_disposed || !CanEdit || _sourceMode)
        {
            return;
        }

        var html = operation == "insertTable"
            ? await InvokeHtmlAsync("insertTable", 3, 3)
            : await InvokeHtmlAsync("tableOperation", operation);

        if (html is null)
        {
            return;
        }

        await CommitHtmlAsync(html);
    }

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

    private async Task ApplyLinkAsync()
    {
        var url = NormalizeUrl(_linkUrl);
        if (url is null)
        {
            return;
        }

        await ExecAsync("createLink", url);
        _linkOpen = false;
        await InvokeAsync(StateHasChanged);
    }

    private async Task RemoveLinkAsync()
    {
        await ExecAsync("unlink");
        _linkOpen = false;
        await InvokeAsync(StateHasChanged);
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

    private async Task InsertImageAsync()
    {
        var url = NormalizeUrl(_imageUrl);
        if (url is null || _disposed || !CanEdit || _sourceMode)
        {
            return;
        }

        var html = await InvokeHtmlAsync("insertImage", url);
        if (html is null)
        {
            return;
        }

        _imageOpen = false;
        await CommitHtmlAsync(html);
    }

    private void CloseToolbarForms()
    {
        _linkOpen = false;
        _imageOpen = false;
    }

    private Task ToggleSourceAsync()
    {
        if (!CanEdit)
        {
            return Task.CompletedTask;
        }

        return _sourceMode ? ApplySourceAsync() : EnterSourceAsync();
    }

    private async Task EnterSourceAsync()
    {
        _sourceDraft = await GetHtmlAsync();
        _sourceMode = true;
        await InvokeAsync(StateHasChanged);
    }

    private async Task ApplySourceAsync()
    {
        var html = Sanitize(_sourceDraft);
        _sourceMode = false;
        _needsDomSync = true;
        _lastSeenValue = html;
        _hasPendingExternalValue = false;

        var changed = !string.Equals(Value, html, StringComparison.Ordinal);
        Value = html;

        if (changed)
        {
            await ValueChanged.InvokeAsync(Value);
            EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        }

        await InvokeAsync(StateHasChanged);
    }

    private async Task CancelSourceAsync()
    {
        _sourceMode = false;
        _sourceDraft = Value;
        _needsDomSync = true;
        await InvokeAsync(StateHasChanged);
    }

    private void HandleSourceInput(ChangeEventArgs args) => _sourceDraft = args.Value?.ToString();

    private void HandleLinkInput(ChangeEventArgs args) => _linkUrl = args.Value?.ToString();

    private void HandleImageInput(ChangeEventArgs args) => _imageUrl = args.Value?.ToString();

    private Task CommitHtmlAsync(string? html)
    {
        var next = Sanitize(html);

        _lastDomHtml = next;
        _lastSeenValue = next;
        _hasPendingExternalValue = false;

        if (string.Equals(Value, next, StringComparison.Ordinal))
        {
            return Task.CompletedTask;
        }

        Value = next;
        return CommitAsync(next);
    }

    private async Task CommitAsync(string? next)
    {
        await ValueChanged.InvokeAsync(next);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
        await InvokeAsync(StateHasChanged);
    }

    private async Task ApplyDomSyncAsync()
    {
        if (!_bound || _module is null || _sourceMode)
        {
            return;
        }

        if (!_hasPendingExternalValue && !_needsDomSync)
        {
            return;
        }

        var html = Value ?? string.Empty;
        _hasPendingExternalValue = false;
        _needsDomSync = false;
        _lastDomHtml = Value;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "setEditorHtml", _root, html);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private async Task<string?> InvokeHtmlAsync(string identifier, params object?[] arguments)
    {
        if (_disposed || _module is null || !_bound || _sourceMode)
        {
            return null;
        }

        var args = new object?[arguments.Length + 1];
        args[0] = _root;
        arguments.CopyTo(args, 1);

        try
        {
            return await _module.InvokeAsync<string?>(identifier, args);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            return null;
        }
    }

    private string? Sanitize(string? html) => SanitizeHtml is null ? html : SanitizeHtml(html);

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
            text.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase) ||
            text.StartsWith('/') ||
            text.StartsWith('#'))
        {
            return text;
        }

        return text.Contains('.') && !text.Any(char.IsWhiteSpace) ? $"https://{text}" : null;
    }

    private string BuildSignature() =>
        string.Concat(
            Placeholder ?? string.Empty,
            "|", PasteAsPlainText ? '1' : '0');

    private async Task DetachAsync()
    {
        if (!_bound || _module is null)
        {
            return;
        }

        _bound = false;
        _boundSignature = null;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindEditor", _root);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await DetachAsync();
        _self?.Dispose();
        _validationWatcher.Dispose();
        GC.SuppressFinalize(this);
    }
}
