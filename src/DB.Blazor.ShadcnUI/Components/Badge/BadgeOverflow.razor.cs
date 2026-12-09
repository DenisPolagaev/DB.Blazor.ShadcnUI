using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using System.Text.Json;

namespace DB.Blazor.ShadcnUI.Components;

public partial class BadgeOverflow : ShadcnComponent
{
    /// <summary>The overflow module; the library has no single JS entry point for it.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-badge-overflow.js";

    [Inject] private IJSRuntime Js { get; set; } = default!;

    /// <summary>The badges shown before the +N counter; the server renders at most this many.</summary>
    [Parameter] public int Max { get; set; } = 3;

    /// <summary>The values to show; the full list is the accessible name of the row.</summary>
    [Parameter] public IReadOnlyList<string> Items { get; set; } = Array.Empty<string>();

    /// <summary>Renders one item; the default is a secondary <see cref="Badge"/>.</summary>
    [Parameter] public RenderFragment<string>? RenderItem { get; set; }

    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<BadgeOverflow>? _self;
    private IReadOnlyList<string>? _boundItems;
    private int _boundMax = -1;
    private bool _needsBind = true;
    private bool _disposed;

    private static string CountClasses =>
        "inline-flex h-5 w-fit shrink-0 items-center justify-center rounded-4xl border border-transparent " +
        "bg-muted px-2 text-xs font-medium text-muted-foreground";

    private int EffectiveMax => Max < 0 ? 0 : Max;

    private int VisibleCount => Math.Min(Items.Count, EffectiveMax);

    private int HiddenCount => Math.Max(0, Items.Count - EffectiveMax);

    private string? TitleText => Items.Count == 0 ? null : string.Join(", ", Items);

    private string ItemsJson => JsonSerializer.Serialize(Items);

    private string? Classes => MergeClass("cn-badge-overflow flex flex-nowrap items-center gap-1 overflow-hidden");

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed || Items.Count == 0)
        {
            return;
        }

        if (!_needsBind && ReferenceEquals(_boundItems, Items) && _boundMax == Max)
        {
            return;
        }

        try
        {
            // The shared per-runtime module cache (ShadcnJs): importing per component instance is a
            // separate interop round trip on Blazor Server, exactly like the carousel.
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // A hand-written JS runtime mock can answer the import with null: the markup is
                // still correct, only the width-aware trimming is missing.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindBadgeOverflow", _root, _self);
            _boundItems = Items;
            _boundMax = Max;
            _needsBind = false;
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Prerender or a disconnected circuit: keep the request so a later render can retry.
            _needsBind = true;
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (_module is not null && _self is not null && !_needsBind)
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindBadgeOverflow", _root);
            }
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // The circuit is already gone; there is nothing left to detach from.
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
