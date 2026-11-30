using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Owns the lifetime of one <c>wwwroot/dp-input-mask.js</c> binding. The formatter lives on the
/// .NET side (<see cref="MaskFormatter"/>); this bridge only hands the element, the mask and a
/// callback reference to the browser module, which keeps the caret in place while the user types.
/// </summary>
/// <remarks>
/// <para>
/// Both <c>Input</c> and <c>InputGroupInput</c> use the bridge, so the interop path, the module
/// import cache and the dispose/unbind rules are written once. The module is imported through
/// <see cref="ShadcnJs.ImportAsync"/>, which is cached per <see cref="IJSRuntime"/>.
/// </para>
/// <para>
/// The paste path is the only browser-to-.NET notification: the module prevents the native paste,
/// writes the formatted value itself and calls <see cref="OnMaskPaste"/> so Blazor updates
/// <c>Value</c> without a synthetic DOM event. Ordinary typing is formatted by the module before
/// Blazor's delegated <c>@oninput</c> handler reads the element, so no extra round trip is needed.
/// </para>
/// </remarks>
internal sealed class InputMaskBridge : IAsyncDisposable
{
    /// <summary>The ES module that formats the element in place.</summary>
    public const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-input-mask.js";

    private readonly Func<string, string?, Task> _onPaste;
    private IJSObjectReference? _module;
    private DotNetObjectReference<InputMaskBridge>? _self;
    private ElementReference _element;
    private bool _hasElement;
    private string? _mask;
    private char _placeholder;
    private bool _disposed;

    /// <summary>Creates a bridge whose paste callback commits the already-formatted values.</summary>
    public InputMaskBridge(Func<string, string?, Task> onPaste)
    {
        _onPaste = onPaste;
    }

    /// <summary>
    /// Binds the element when the mask/placeholder or the element changed. Safe to call on every
    /// render: an unchanged tuple is a no-op, and a failed import (prerender, older package) keeps
    /// the server-side formatting, which is the documented fallback.
    /// </summary>
    public async Task AttachAsync(IJSRuntime js, ElementReference element, string mask, char placeholder)
    {
        if (_disposed)
        {
            return;
        }

        var elementChanged = !_hasElement || !_element.Equals(element);
        _element = element;
        _hasElement = true;

        if (!elementChanged && string.Equals(_mask, mask, StringComparison.Ordinal) && _placeholder == placeholder)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(
                _module,
                "bindInputMask",
                element,
                _self,
                new { mask, placeholder = placeholder.ToString() });

            _mask = mask;
            _placeholder = placeholder;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // A prerendered page or a closed circuit keeps the C#-formatted value. Leaving the
            // cached tuple stale makes the next render retry the import.
        }
    }

    /// <summary>Removes the listeners from the element but keeps the module for a later rebind.</summary>
    public async Task DetachAsync()
    {
        if (_module is null || !_hasElement)
        {
            _hasElement = false;
            _mask = null;
            return;
        }

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindInputMask", _element, _self);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }

        _hasElement = false;
        _mask = null;
    }

    /// <summary>The module's paste callback: both strings are already formatted by the browser.</summary>
    [JSInvokable]
    public Task OnMaskPaste(string masked, string? unmasked) => _onPaste(masked, unmasked);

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
        _self = null;
        _module = null;
        GC.SuppressFinalize(this);
    }
}
