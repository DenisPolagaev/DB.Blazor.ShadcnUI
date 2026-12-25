using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// The keyboard-shortcut, command-palette and screen-reader announcement half of
/// <see cref="DataTable{TItem}"/>: Ctrl/Cmd+K (or Ctrl/Cmd+Shift+F) opens the filter palette,
/// Escape clears the row selection, Delete/Backspace removes a focused filter chip, and a
/// debounced live region announces the filtered result count and page.
/// </summary>
public partial class DataTable<TItem>
{
    private const int AnnouncementDelayMilliseconds = 500;

    private bool _commandFilterOpen;
    private string _announcementText = string.Empty;
    private (int FilteredCount, int Page, int PageCount)? _announcementKey;
    private string? _boundPinnedSignature;
    private int? _boundShortcutsSignature;
    private bool _shortcutsBound;

    /// <summary>Opens or closes the command-palette filter dialog.</summary>
    public async Task ToggleCommandFilterAsync()
    {
        if (!ShowCommandFilter)
        {
            return;
        }

        _commandFilterOpen = !_commandFilterOpen;
        StateHasChanged();
        await Task.CompletedTask;
    }

    private Task OnCommandFilterOpenChangedAsync(bool open)
    {
        if (_commandFilterOpen == open)
        {
            return Task.CompletedTask;
        }

        _commandFilterOpen = open;
        StateHasChanged();
        return Task.CompletedTask;
    }

    /// <summary>
    /// The JavaScript shortcut bridge: <c>command-filter</c> toggles the palette and
    /// <c>clear-selection</c> clears a non-empty row selection while no editor is open.
    /// </summary>
    [JSInvokable]
    public async Task OnShortcutAsync(string? action)
    {
        if (string.Equals(action, "command-filter", StringComparison.Ordinal))
        {
            await ToggleCommandFilterAsync();
        }
        else if (string.Equals(action, "clear-selection", StringComparison.Ordinal) &&
                 _selected.Count > 0 &&
                 _rowEdit is null &&
                 _editingRowKey is null)
        {
            await ClearSelectionAsync();
        }
        else if (string.Equals(action, "undo", StringComparison.Ordinal) && EnableUndoRedo)
        {
            await UndoAsync();
        }
        else if (string.Equals(action, "redo", StringComparison.Ordinal) && EnableUndoRedo)
        {
            await RedoAsync();
        }
    }

    private async Task AfterRenderShortcutsAsync()
    {
        var signature = (ShowCommandFilter ? 1 : 0) | (ShowFilterChips ? 2 : 0) | (CanSelect ? 4 : 0) |
                        (EnableUndoRedo ? 8 : 0);
        var pinnedSignature = PinnedOffsetsSignature();
        var needsShortcutBind = !_shortcutsBound || _boundShortcutsSignature != signature;
        var needsPinnedSync = !string.Equals(_boundPinnedSignature, pinnedSignature, StringComparison.Ordinal);
        var announcement = NextAnnouncement();

        if (!needsShortcutBind && !needsPinnedSync && announcement is null)
        {
            return;
        }

        try
        {
            _resizeModule ??= await ShadcnJs.ImportAsync(Js, ResizeModulePath);
            if (_resizeModule is not null)
            {
                if (needsShortcutBind)
                {
                    _resizeReference ??= DotNetObjectReference.Create(this);
                    await ShadcnJs.InvokeVoidAsync(
                        _resizeModule,
                        "bindShortcuts",
                        _rootElement,
                        _resizeReference,
                        new { commandFilter = ShowCommandFilter, undoRedo = EnableUndoRedo });
                    _shortcutsBound = true;
                    _boundShortcutsSignature = signature;
                }

                if (needsPinnedSync)
                {
                    await ShadcnJs.InvokeVoidAsync(_resizeModule, "syncPinnedOffsets", _rootElement);
                    _boundPinnedSignature = pinnedSignature;
                }

                if (announcement is { } pending)
                {
                    await ShadcnJs.InvokeVoidAsync(
                        _resizeModule,
                        "announce",
                        _rootElement,
                        pending.Text,
                        AnnouncementDelayMilliseconds);
                    _announcementKey = pending.Key;
                }
            }
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // Prerendering or a disconnected circuit cannot bind browser listeners; the table still
            // works and the next render retries.
        }
    }

    private string PinnedOffsetsSignature()
    {
        StringBuilder? builder = null;
        foreach (var column in RenderedColumns)
        {
            var pinning = PinningOf(column);
            if (pinning == DataTableColumnPinning.None)
            {
                continue;
            }

            builder ??= new StringBuilder();
            builder.Append(column.Id).Append(':').Append((int)pinning).Append(':');
            if (EffectiveColumnWidth(column) is { } width)
            {
                builder.Append(width.ToString("R", CultureInfo.InvariantCulture));
            }

            builder.Append('|');
        }

        return builder?.ToString() ?? string.Empty;
    }

    private async Task UnbindShortcutsAsync()
    {
        if (!_shortcutsBound || _resizeModule is null)
        {
            _shortcutsBound = false;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_resizeModule, "unbindShortcuts", _rootElement);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            // A circuit that is already gone must not break disposal.
        }

        _shortcutsBound = false;
    }

    private ((int FilteredCount, int Page, int PageCount) Key, string Text)? NextAnnouncement()
    {
        if (_disposed)
        {
            return null;
        }

        var view = View;
        var key = (view.FilteredCount, view.Page, view.PageCount);
        if (_announcementKey == key)
        {
            return null;
        }

        return (key, ShadcnLocalizer.Format("ResultsPage", view.FilteredCount, view.Page, view.PageCount));
    }
}
