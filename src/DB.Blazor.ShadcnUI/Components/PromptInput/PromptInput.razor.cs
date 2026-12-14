using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui-style <c>PromptInput</c>: the chat composer of prompt-kit
/// (<c>components/prompt-kit/prompt-input.tsx</c>) as one component - a frame with an auto-growing
/// textarea, file attachments, a character counter, custom action slots and a send/stop button.
/// </summary>
/// <remarks>
/// <para>
/// The contract mirrors the upstream primitives (<c>PromptInput</c>, <c>PromptInputTextarea</c>,
/// <c>PromptInputActions</c>) but collapses them into a single component whose behaviour is driven
/// by parameters, not by children: <see cref="Value"/> is two-way bound, <see cref="Submitted"/>
/// carries the text and the attachments, <see cref="Stopped"/> is raised by the stop button while
/// <see cref="IsStreaming"/> is on. <see cref="Actions"/> and <see cref="Footer"/> are the
/// composition slots (a model picker, a toolbar, a hint), so no context plumbing is required.
/// </para>
/// <para>
/// Enter sends when <see cref="SubmitOnEnter"/> is on (Shift+Enter inserts a newline) and
/// Ctrl/Command+Enter always sends. The browser's own newline after an Enter send is rolled back,
/// so the composer never keeps a stray empty line; switching the value off in the submit handler
/// therefore leaves an empty box. Files arrive through the native
/// <see cref="InputFile"/> - the attach label opens the picker and the same input is stretched over
/// the frame while a drag is in flight, because Blazor's <see cref="DragEventArgs"/> cannot carry
/// files. <c>dp-prompt-input.js</c> only measures the textarea and moves focus.
/// </para>
/// </remarks>
public partial class PromptInput : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-prompt-input.js";
    private static readonly TimeSpan DragLeaveDelay = TimeSpan.FromMilliseconds(120);

    private readonly EditContextValidationWatcher _validationWatcher;

    private readonly List<PromptAttachment> _fallbackAttachments = [];

    private ElementReference _textarea;
    private ElementReference _boundElement;
    private IJSObjectReference? _module;
    private CancellationTokenSource? _dragLeave;
    private bool _isDragging;
    private bool _bound;
    private bool _disposed;
    private string? _lastMeasuredValue;
    private int _lastMeasuredHeight;
    private string? _enterSubmitted;
    private int _version;
    private bool _refocus;

    /// <summary>Creates the composer and its validation-state watcher.</summary>
    public PromptInput()
    {
        _validationWatcher = new EditContextValidationWatcher(() => InvokeAsync(StateHasChanged));
    }

    /// <summary>Injected JS runtime (the resize/focus module).</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used only to notify <c>EditForm</c> and read validity.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>The textarea value (<c>@bind-Value</c>).</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Value change callback, fired on every keystroke.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>Expression for <c>EditForm</c> validation and <c>aria-invalid</c>.</summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Raised with the text and attachments when the composer is submitted.</summary>
    [Parameter]
    public EventCallback<PromptSubmit> Submitted { get; set; }

    /// <summary>Raised when the stop button is pressed while <see cref="IsStreaming"/> is on.</summary>
    [Parameter]
    public EventCallback Stopped { get; set; }

    /// <summary>Shows the stop button instead of send and suppresses submission.</summary>
    [Parameter]
    public bool IsStreaming { get; set; }

    /// <summary>
    /// Lifecycle of the composer's request: renders <c>data-status</c> and <c>aria-busy="true"</c>
    /// while <see cref="AiPartStatus.Running"/>. <see cref="IsStreaming"/> implies
    /// <see cref="AiPartStatus.Running"/> when this is <see langword="null"/>.
    /// </summary>
    [Parameter]
    public AiPartStatus? Status { get; set; }

    /// <summary>Disables the textarea, the file input and both buttons.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Maximum text length; <c>0</c> (the default) means unlimited and hides the counter.</summary>
    [Parameter]
    public int MaxLength { get; set; }

    /// <summary>Render the attachment chips and the attach button; on by default.</summary>
    [Parameter]
    public bool ShowAttachments { get; set; } = true;

    /// <summary>The controlled attachment list; edits are reported through <see cref="AttachmentsChanged"/>.</summary>
    [Parameter]
    public IReadOnlyList<PromptAttachment>? Attachments { get; set; }

    /// <summary>Raised with the new list after a file is added or removed.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<PromptAttachment>> AttachmentsChanged { get; set; }

    /// <summary>Raised for every file the composer refuses (too large, too many, unreadable).</summary>
    [Parameter]
    public EventCallback<PromptInputRejection> Rejected { get; set; }

    /// <summary>Placeholder of the textarea.</summary>
    [Parameter]
    public string? Placeholder { get; set; }

    /// <summary>Accessible name of the textarea; defaults to a localized "Message prompt".</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Native <c>name</c> of the textarea.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Slot between the attach button and the send/stop button (a model picker, a toolbar).</summary>
    [Parameter]
    public RenderFragment? Actions { get; set; }

    /// <summary>Slot below the action row (a hint, a disclaimer).</summary>
    [Parameter]
    public RenderFragment? Footer { get; set; }

    /// <summary>Enter sends; Shift+Enter inserts a newline. Ctrl/Command+Enter always sends.</summary>
    [Parameter]
    public bool SubmitOnEnter { get; set; } = true;

    /// <summary>The tallest the textarea grows to, in pixels (the upstream <c>maxHeight</c>).</summary>
    [Parameter]
    public int MaxHeight { get; set; } = 240;

    /// <summary>The <c>accept</c> list of the file input (<c>image/*,.pdf</c>).</summary>
    [Parameter]
    public string? Accept { get; set; }

    /// <summary>Allows more than one file per picker/drop; on by default.</summary>
    [Parameter]
    public bool Multiple { get; set; } = true;

    /// <summary>The maximum number of attachments; <c>0</c> means unlimited.</summary>
    [Parameter]
    public int MaxFileCount { get; set; } = 5;

    /// <summary>The maximum size of one file in bytes; <c>0</c> means unlimited.</summary>
    [Parameter]
    public long MaxFileSize { get; set; } = 10 * 1024 * 1024;

    /// <summary>True when the composer has something to send and is neither disabled nor streaming.</summary>
    public bool CanSubmit =>
        !Disabled &&
        !IsStreaming &&
        (VisibleAttachments.Count > 0 || !string.IsNullOrWhiteSpace(Value));

    /// <summary>True when the text is longer than <see cref="MaxLength"/>.</summary>
    public bool IsOverLimit => MaxLength > 0 && (Value?.Length ?? 0) > MaxLength;

    /// <summary>The attachments currently rendered: the controlled list, or the internal one.</summary>
    public IReadOnlyList<PromptAttachment> VisibleAttachments =>
        ShowAttachments ? Attachments ?? _fallbackAttachments : [];

    private string? EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Message prompt");

    private AiPartStatus? EffectiveStatus => Status ?? (IsStreaming ? AiPartStatus.Running : null);

    private string? StatusName => EffectiveStatus?.ToDataValue();

    private string? CounterText => string.Format(
        ShadcnLocalizer.CurrentCulture,
        "{0}/{1}",
        (Value?.Length ?? 0).ToString(CultureInfo.InvariantCulture),
        MaxLength.ToString(CultureInfo.InvariantCulture));

    private bool IsInvalid => EditContextBridge.IsInvalid(CurrentEditContext, ValueExpression);

    private string? Classes => MergeClass(
        "cn-prompt-input group/prompt-input relative flex w-full min-w-0 cursor-text flex-col gap-1 " +
        "rounded-3xl border border-input bg-background p-2 shadow-xs " +
        "data-[disabled=true]:cursor-not-allowed data-[disabled=true]:opacity-60");

    private string? TextareaClasses => "cn-prompt-input-textarea min-h-[44px] w-full resize-none border-none " +
        "bg-transparent px-1 py-1.5 text-sm text-foreground outline-none " +
        "placeholder:text-muted-foreground disabled:cursor-not-allowed focus-visible:outline-none";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        _validationWatcher.Attach(CurrentEditContext);

        if (Disabled || !ShowAttachments)
        {
            _isDragging = false;
        }
    }

    /// <summary>Moves focus into the textarea.</summary>
    public async Task FocusAsync()
    {
        if (Disabled || _disposed)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is not null)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "promptInputFocus", _textarea);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender / no JS: focus is a convenience, the textarea is still usable.
        }
    }

    /// <summary>Removes one attachment and reports the new list.</summary>
    /// <param name="attachment">The chip to remove; matched by <see cref="PromptAttachment.Id"/>.</param>
    public async Task RemoveAttachmentAsync(PromptAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);

        var next = VisibleAttachments
            .Where(item => !string.Equals(item.Id, attachment.Id, StringComparison.Ordinal))
            .ToList();

        await SetAttachmentsAsync(next);
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!_bound || !_boundElement.Equals(_textarea))
        {
            _bound = true;
            _boundElement = _textarea;
            try
            {
                _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
                if (_module is not null)
                {
                    await ShadcnJs.InvokeVoidAsync(_module, "promptInputBind", _textarea, MaxHeight);
                }
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        // The value is rendered from C#, so a programmatic change (a clear after submit) needs one
        // measure as well; otherwise the box keeps the previous height.
        if (_refocus)
        {
            _refocus = false;
            await FocusAsync();
        }

        var value = Value ?? string.Empty;
        if (!string.Equals(value, _lastMeasuredValue, StringComparison.Ordinal) || MaxHeight != _lastMeasuredHeight)
        {
            _lastMeasuredValue = value;
            _lastMeasuredHeight = MaxHeight;
            try
            {
                if (_module is not null)
                {
                    await ShadcnJs.InvokeVoidAsync(_module, "promptInputResize", _textarea, MaxHeight);
                }
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }
    }

    private async Task HandleInputAsync(ChangeEventArgs args)
    {
        var text = args.Value?.ToString() ?? string.Empty;

        if (_enterSubmitted is { } submitted)
        {
            _enterSubmitted = null;
            if (string.Equals(text, submitted + "\n", StringComparison.Ordinal) ||
                string.Equals(text, submitted + "\r\n", StringComparison.Ordinal))
            {
                // A send on Enter lets the browser insert its default newline after the handler.
                // Rolling it back keeps the consumer's value unchanged; the keyed textarea drops
                // the stray line from the DOM and the composer keeps focus.
                _version++;
                _refocus = true;
                return;
            }
        }

        if (MaxLength > 0 && text.Length > MaxLength)
        {
            // `maxlength` already blocks typing; this covers a programmatic value and a paste in a
            // browser that ignores the attribute.
            text = text[..MaxLength];
        }

        Value = text;
        await ValueChanged.InvokeAsync(text);
        EditContextBridge.NotifyFieldChanged(CurrentEditContext, ValueExpression);
    }

    private async Task HandleKeyDownAsync(KeyboardEventArgs args)
    {
        if (!string.Equals(args.Key, "Enter", StringComparison.Ordinal))
        {
            return;
        }

        var command = args.CtrlKey || args.MetaKey;
        if (command || (SubmitOnEnter && !args.ShiftKey))
        {
            if (!CanSubmit)
            {
                return;
            }

            _enterSubmitted = Value ?? string.Empty;
            await SubmitAsync();
            return;
        }

        _enterSubmitted = null;
    }

    private async Task HandleSubmitAsync() => await SubmitAsync();

    private async Task SubmitAsync()
    {
        if (!CanSubmit)
        {
            return;
        }

        var submit = new PromptSubmit(Value, VisibleAttachments.ToArray());
        await Submitted.InvokeAsync(submit);
    }

    private async Task HandleStopAsync()
    {
        if (Disabled)
        {
            return;
        }

        await Stopped.InvokeAsync();
    }

    private async Task HandleFrameClickAsync(MouseEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        await FocusAsync();
    }

    private Task HandleInputFileChangeAsync(InputFileChangeEventArgs args) => AddBrowserFilesAsync(args);

    private Task HandleDropFilesAsync(InputFileChangeEventArgs args)
    {
        _isDragging = false;
        return AddBrowserFilesAsync(args);
    }

    private async Task AddBrowserFilesAsync(InputFileChangeEventArgs args)
    {
        if (Disabled || args.FileCount == 0)
        {
            return;
        }

        IReadOnlyList<IBrowserFile> files;
        try
        {
            // Read every file so the composer itself can reject the overflow instead of letting
            // InputFile throw before the consumer sees a per-file reason.
            files = args.GetMultipleFiles(int.MaxValue);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            return;
        }

        var next = VisibleAttachments.ToList();
        var changed = false;

        foreach (var file in files)
        {
            if (MaxFileCount > 0 && next.Count >= MaxFileCount)
            {
                await RejectAsync(new PromptInputRejection(
                    file.Name,
                    PromptInputRejectionReason.TooMany,
                    ShadcnLocalizer.Format("At most {0} files can be attached.", MaxFileCount)));
                continue;
            }

            if (MaxFileSize > 0 && file.Size > MaxFileSize)
            {
                await RejectAsync(new PromptInputRejection(
                    file.Name,
                    PromptInputRejectionReason.TooLarge,
                    ShadcnLocalizer.Format("The file must be {0} or smaller.", FileUploadItem.FormatSize(MaxFileSize))));
                continue;
            }

            byte[]? data = null;
            try
            {
                await using var stream = file.OpenReadStream(MaxFileSize > 0 ? MaxFileSize : long.MaxValue);
                using var buffer = new MemoryStream();
                await stream.CopyToAsync(buffer);
                data = buffer.ToArray();
            }
            catch (Exception exception) when (exception is IOException or InvalidOperationException or NotSupportedException)
            {
                await RejectAsync(new PromptInputRejection(
                    file.Name,
                    PromptInputRejectionReason.Unreadable,
                    ShadcnLocalizer.Get("The file could not be read.")));
                continue;
            }

            next.Add(new PromptAttachment
            {
                Id = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture),
                Name = file.Name,
                Size = file.Size,
                ContentType = file.ContentType,
                Data = data,
            });
            changed = true;
        }

        if (changed)
        {
            await SetAttachmentsAsync(next);
        }
    }

    private async Task SetAttachmentsAsync(IReadOnlyList<PromptAttachment> next)
    {
        _fallbackAttachments.Clear();
        _fallbackAttachments.AddRange(next);
        await AttachmentsChanged.InvokeAsync(next);
    }

    private async Task RejectAsync(PromptInputRejection rejection) => await Rejected.InvokeAsync(rejection);

    private Task HandleDragEnter(DragEventArgs args)
    {
        CancelDragLeave();
        if (Disabled || !ShowAttachments)
        {
            return Task.CompletedTask;
        }

        _isDragging = true;
        StateHasChanged();
        return Task.CompletedTask;
    }

    private Task HandleDragOver(DragEventArgs args)
    {
        CancelDragLeave();
        if (Disabled || !ShowAttachments)
        {
            return Task.CompletedTask;
        }

        if (!_isDragging)
        {
            _isDragging = true;
            StateHasChanged();
        }

        return Task.CompletedTask;
    }

    private Task HandleDragLeave(DragEventArgs args)
    {
        // The overlay mounted during the drag is a child of the frame, so moving onto it fires
        // `dragleave` here. A short delay lets the following `dragover` (which bubbles from the
        // overlay) cancel the clear instead of tearing the drop target down mid-drag.
        CancelDragLeave();
        _dragLeave = new CancellationTokenSource();
        _ = ClearDraggingAsync(_dragLeave.Token);
        return Task.CompletedTask;
    }

    private async Task ClearDraggingAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(DragLeaveDelay, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed || !_isDragging)
        {
            return;
        }

        _isDragging = false;
        await InvokeAsync(StateHasChanged);
    }

    private Task HandleDrop(DragEventArgs args)
    {
        CancelDragLeave();
        _isDragging = false;
        StateHasChanged();
        return Task.CompletedTask;
    }

    private void CancelDragLeave()
    {
        _dragLeave?.Cancel();
        _dragLeave?.Dispose();
        _dragLeave = null;
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        CancelDragLeave();
        _validationWatcher.Dispose();

        if (_bound && _module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "promptInputUnbind", _boundElement);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        GC.SuppressFinalize(this);
    }
}
