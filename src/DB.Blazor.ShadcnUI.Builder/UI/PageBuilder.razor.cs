using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Builder;

/// <summary>The three-pane block and component studio.</summary>
public partial class PageBuilder : ComponentBase, IAsyncDisposable
{
    private const string DragModulePath = "./_content/DB.Blazor.ShadcnUI.Builder/builder-drag.js";
    private const string PreviewModulePath = "./_content/DB.Blazor.ShadcnUI.Builder/builder-preview.js";

    private IPageStore? _store;
    private IJSObjectReference? _dragModule;
    private IJSObjectReference? _previewModule;
    private IJSObjectReference? _previewListener;
    private DotNetObjectReference<PageBuilder>? _self;
    private ElementReference _studio;
    private Mode _mode = Mode.Edit;
    private bool _fullPreview;
    private bool _frameStale;
    private bool _showJson;
    private bool _busy;
    private bool _disposed;
    private string? _status;

    /// <summary>What the stage shows: the editable canvas or the page at a device width.</summary>
    private enum Mode
    {
        Edit,
        Desktop,
        Tablet,
        Mobile,
    }

    /// <summary>JS runtime, used by the default <c>localStorage</c> store, the drag and the preview.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The state of the page being edited.</summary>
    public PageBuilderState State { get; private set; } = default!;

    private string JsonText => State.ToJson();

    /// <summary>The container the next palette item goes into, or <c>null</c>.</summary>
    private string? AddHint =>
        State.SelectedSection is { } selected
            ? State.AcceptsChildren(selected) && selected.Children.Count == 0
                ? $"Adding into {State.SelectedDescriptor?.Title ?? "the container"}."
                : $"Adding after {State.SelectedDescriptor?.Title ?? "the node"}."
            : "Adding to the end of the page.";

    private bool FrameMounted => _fullPreview || _mode != Mode.Edit;

    private string DeviceName => (_mode == Mode.Edit ? Mode.Desktop : _mode).ToString().ToLowerInvariant();

    /// <summary>
    /// The preview source relative to the app base, so the same builder works at "/" and under a
    /// GitHub Pages project path. Absolute URLs are left alone.
    /// </summary>
    private string? PreviewSource =>
        PreviewUrl is { Length: > 0 } url && url[0] == '/' && (url.Length == 1 || url[1] != '/')
            ? (url == "/" ? "./" : url[1..])
            : PreviewUrl;

    private string DeviceWidth => DeviceName switch
    {
        "tablet" => "w-[820px] max-w-full",
        "mobile" => "w-[390px] max-w-full",
        _ => "w-full",
    };

    private bool IsActive(Mode mode) => _mode == mode;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        State = new PageBuilderState(InitialDocument, Catalog);
        State.Changed += HandleChanged;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _self = DotNetObjectReference.Create(this);

            // The bridge is wired before any frame exists, so the frame's first "ready" cannot be
            // missed; the drag module owns the whole studio, because it also drags from the palette.
            await AttachDragAsync();
            await AttachPreviewAsync();

            if (InitialDocument is null)
            {
                await RestoreAsync();
            }

            return;
        }

        if (_frameStale && FrameMounted)
        {
            _frameStale = false;
            await SendToPreviewAsync();
        }
    }

    private async Task AttachDragAsync()
    {
        try
        {
            _dragModule = await Js.InvokeAsync<IJSObjectReference>("import", DragModulePath);

            if (_dragModule is null || _self is null)
            {
                return;
            }

            await _dragModule.InvokeVoidAsync("attach", _self, _studio);
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            // No JS (prerender, a disconnected circuit, a test host): the arrows and the palette
            // still edit the page.
        }
    }

    private async Task AttachPreviewAsync()
    {
        try
        {
            _previewModule = await Js.InvokeAsync<IJSObjectReference>("import", PreviewModulePath);

            if (_previewModule is null || _self is null)
            {
                return;
            }

            _previewListener = await _previewModule.InvokeAsync<IJSObjectReference>("listen", _self);
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            // The device widths fall back to the inline renderer.
        }
    }

    private async Task RestoreAsync()
    {
        _store = ResolveStore();

        if (_store is null)
        {
            return;
        }

        try
        {
            if (await _store.LoadAsync() is { } saved)
            {
                State.Load(saved);
                _status = "Loaded the page saved in this browser.";
            }
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            _status = "Page storage is unavailable here; edits stay in memory.";
        }

        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    private IPageStore? ResolveStore() =>
        Store ?? (PersistToLocalStorage ? new LocalStoragePageStore(Js) : null);

    private void HandleChanged()
    {
        if (FrameMounted)
        {
            _frameStale = true;
        }

        _ = InvokeAsync(StateHasChanged);
    }

    private void OnTitleChanged(ChangeEventArgs args) => State.SetTitle(args.Value?.ToString());

    private void SetMode(Mode mode)
    {
        if (_mode == mode)
        {
            return;
        }

        _mode = mode;
        _frameStale = FrameMounted;
    }

    private void OpenPreview()
    {
        _fullPreview = true;
        _frameStale = true;
    }

    private void RefreshPreview()
    {
        _frameStale = true;
        StateHasChanged();
    }

    private void ClosePreview()
    {
        _fullPreview = false;
        _frameStale = FrameMounted;
    }

    private Task AddAsync(string slug)
    {
        if (State.SelectedSection is { } selected)
        {
            // Fill an empty container; otherwise land next to what is selected, so a preset never
            // silently nests into another preset.
            if (State.AcceptsChildren(selected) && selected.Children.Count == 0)
            {
                State.Add(slug, selected.Id);
                return RevealSelectedAsync();
            }

            var path = State.SelectedPath;
            var parentId = path.Count > 1 ? path[^2].Id : null;
            var (index, _) = State.Position(selected.Id);
            State.Add(slug, parentId, index + 1);
            return RevealSelectedAsync();
        }

        State.Add(slug);
        return RevealSelectedAsync();
    }

    /// <summary>Brings the freshly added node into view, so a long page does not hide it.</summary>
    private async Task RevealSelectedAsync()
    {
        if (_dragModule is null || _disposed)
        {
            return;
        }

        try
        {
            await _dragModule.InvokeVoidAsync("reveal");
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            // No JS: the node is still selected, the inspector shows it.
        }
    }

    /// <summary>Called by <c>builder-drag.js</c> when a node is dropped on the canvas.</summary>
    /// <param name="nodeId">The dragged node.</param>
    /// <param name="parentId">The target container, or <c>null</c> for the page root.</param>
    /// <param name="index">The insertion index inside the container.</param>
    [JSInvokable]
    public void DropNode(string nodeId, string? parentId, int index) => State.Move(nodeId, parentId, index);

    /// <summary>Called by <c>builder-drag.js</c> when a palette item is dropped on the canvas.</summary>
    /// <param name="slug">The catalog slug of the dragged palette item.</param>
    /// <param name="parentId">The target container, or <c>null</c> for the page root.</param>
    /// <param name="index">The insertion index inside the container.</param>
    [JSInvokable]
    public void AddNode(string slug, string? parentId, int index) => State.Add(slug, parentId, index);

    /// <summary>Called by the preview frame (repeatedly, until it gets a document).</summary>
    [JSInvokable]
    public Task SendPreviewDocument() => SendToPreviewAsync();

    /// <summary>Ctrl/Cmd+Z.</summary>
    [JSInvokable]
    public void UndoShortcut() => State.Undo();

    /// <summary>Ctrl/Cmd+Shift+Z or Ctrl+Y.</summary>
    [JSInvokable]
    public void RedoShortcut() => State.Redo();

    /// <summary>Delete or Backspace on the selected node.</summary>
    [JSInvokable]
    public void DeleteSelected()
    {
        if (State.SelectedId is { } id)
        {
            State.Remove(id);
        }
    }

    /// <summary>Escape.</summary>
    [JSInvokable]
    public void ClearSelection() => State.Select(null);

    /// <summary>Selects a node; called by the overlay chip when it is clicked.</summary>
    /// <param name="id">The node id.</param>
    [JSInvokable]
    public void SelectNode(string id) => State.Select(id);

    private async Task SendToPreviewAsync()
    {
        if (_previewModule is null || _disposed)
        {
            return;
        }

        try
        {
            await _previewModule.InvokeVoidAsync("send", State.ToJson());
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            // The frame went away between the handshake and the send.
        }
    }

    private void Undo() => State.Undo();

    private void Redo() => State.Redo();

    private void Reset()
    {
        State.Load(PageDocumentTemplate.Create(State.Catalog));
        _status = "Reset to the starter page.";
    }

    private async Task SaveAsync()
    {
        _store ??= ResolveStore();

        if (_store is null)
        {
            _status = "No page store is configured.";
            return;
        }

        _busy = true;

        try
        {
            await _store.SaveAsync(State.Document);
            _status = "Saved.";
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            _status = "Saving is unavailable in this host.";
        }
        finally
        {
            _busy = false;

            if (!_disposed)
            {
                StateHasChanged();
            }
        }
    }

    private async Task CopyAsync()
    {
        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", JsonText);
            _status = "The page JSON is on the clipboard.";
        }
        catch (Exception exception) when (IsHostLimitation(exception))
        {
            _status = "The clipboard is not available; select the JSON and copy it by hand.";
        }

        if (!_disposed)
        {
            StateHasChanged();
        }
    }

    private static bool IsHostLimitation(Exception exception) =>
        exception is JSException or InvalidOperationException or NotSupportedException or JSDisconnectedException;

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        State.Changed -= HandleChanged;

        try
        {
            if (_dragModule is not null)
            {
                await _dragModule.InvokeVoidAsync("detach");
            }

            if (_previewListener is not null)
            {
                await _previewListener.InvokeVoidAsync("dispose");
                await _previewListener.DisposeAsync();
            }

            if (_dragModule is not null)
            {
                await _dragModule.DisposeAsync();
            }

            if (_previewModule is not null)
            {
                await _previewModule.DisposeAsync();
            }
        }
        catch (Exception exception) when (IsHostLimitation(exception) || exception is TaskCanceledException)
        {
            // The circuit is already gone; nothing left to release in the browser.
        }

        _self?.Dispose();
    }
}
