using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Tour</c> (DiceUI): a step-by-step onboarding overlay that highlights one target at a
/// time and positions a card next to it.
/// </summary>
/// <remarks>
/// <para>
/// The state machine lives here: the current step, the completed/skipped callbacks and the
/// controlled <see cref="Open"/>/<see cref="StepIndex"/> pairs. <c>dp-tour.js</c> owns the DOM work
/// that the renderer cannot express — resolving a CSS selector, scrolling the target into view,
/// cutting a hole in the overlay, positioning the card and its arrow, trapping Tab and handling
/// Escape/Arrow keys.
/// </para>
/// <para>
/// Every keyboard command is also a public .NET method (<see cref="NextAsync"/>,
/// <see cref="PreviousAsync"/>, <see cref="SkipAsync"/>), so a host can drive the tour from its own
/// UI and bUnit can exercise the contract without a browser.
/// </para>
/// </remarks>
public partial class Tour : ShadcnComponent, IAsyncDisposable
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-tour.js";

    private ElementReference _card;
    private ElementReference _overlay;
    private IJSObjectReference? _module;
    private DotNetObjectReference<Tour>? _self;
    private string? _boundSignature;
    private string? _missingSelector;
    private int _internalIndex;
    private int _lastStepIndexParameter;
    private bool _internalOpen;
    private bool _lastSeenOpen;
    private bool _bound;
    private bool _disposed;

    /// <summary>Creates the tour and remembers the initial uncontrolled index.</summary>
    public Tour() => _lastStepIndexParameter = StepIndex;

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        _internalOpen = Open;
        _lastSeenOpen = Open;
    }

    /// <summary>Injected JS runtime used by <c>dp-tour.js</c>.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>Controlled open state; pair it with <see cref="OpenChanged"/> to control the tour.</summary>
    [Parameter]
    public bool Open { get; set; }

    /// <summary>Raised when the tour opens or closes (<c>@bind-Open</c>).</summary>
    [Parameter]
    public EventCallback<bool> OpenChanged { get; set; }

    /// <summary>The steps, in display order.</summary>
    [Parameter]
    public IReadOnlyList<TourStep> Steps { get; set; } = [];

    /// <summary>Replaces the body of every step with arbitrary content for the current <see cref="TourStep"/>.</summary>
    [Parameter]
    public RenderFragment<TourStep>? ItemTemplate { get; set; }

    /// <summary>Controlled zero-based step; pair it with <see cref="StepIndexChanged"/>.</summary>
    [Parameter]
    public int StepIndex { get; set; }

    /// <summary>Raised when the current step changes (<c>@bind-StepIndex</c>).</summary>
    [Parameter]
    public EventCallback<int> StepIndexChanged { get; set; }

    /// <summary>The side used by steps left on <see cref="TourPlacement.Auto"/>; <c>auto</c> by default.</summary>
    [Parameter]
    public TourPlacement Placement { get; set; } = TourPlacement.Auto;

    /// <summary>Renders the dimmed overlay with a cutout around the target (default <c>true</c>).</summary>
    [Parameter]
    public bool ShowOverlay { get; set; } = true;

    /// <summary>Shows the close button, the skip button and allows Escape/outside clicks to close.</summary>
    [Parameter]
    public bool Dismissible { get; set; } = true;

    /// <summary>Shows the "Step 1 of 3" counter in the card header.</summary>
    [Parameter]
    public bool ShowProgress { get; set; } = true;

    /// <summary>Label of the forward button on every step except the last.</summary>
    [Parameter]
    public string? NextText { get; set; }

    /// <summary>Label of the previous button.</summary>
    [Parameter]
    public string? PreviousText { get; set; }

    /// <summary>Label of the skip button.</summary>
    [Parameter]
    public string? SkipText { get; set; }

    /// <summary>Label of the forward button on the last step.</summary>
    [Parameter]
    public string? DoneText { get; set; }

    /// <summary>Raised with the new step after navigation.</summary>
    [Parameter]
    public EventCallback<TourStep> StepChanged { get; set; }

    /// <summary>Raised when the last step's forward button is pressed.</summary>
    [Parameter]
    public EventCallback Completed { get; set; }

    /// <summary>Raised when the tour closes before completion.</summary>
    [Parameter]
    public EventCallback Skipped { get; set; }

    /// <summary>Accessible name of the tour region; localizes to "Product tour" by default.</summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>The zero-based index currently displayed (controlled or internal).</summary>
    public int CurrentIndex
    {
        get
        {
            var last = Math.Max(0, Steps.Count - 1);
            return StepIndexChanged.HasDelegate
                ? Math.Clamp(StepIndex, 0, last)
                : Math.Clamp(_internalIndex, 0, last);
        }
    }

    /// <summary>The step currently displayed, or <c>null</c> when the list is empty or closed.</summary>
    public TourStep? CurrentStep =>
        Steps.Count > 0 && CurrentIndex >= 0 && CurrentIndex < Steps.Count
            ? Steps[CurrentIndex]
            : null;

    /// <summary>True when the last step is displayed.</summary>
    public bool IsLastStep => Steps.Count > 0 && CurrentIndex >= Steps.Count - 1;

    /// <summary>True while the tour is open (controlled or internal).</summary>
    public bool IsOpen => OpenChanged.HasDelegate ? Open : _internalOpen;

    /// <summary>The selector the JS module reported as missing, or <c>null</c>.</summary>
    public string? MissingSelector => _missingSelector;

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("Product tour");

    private string TitleId => $"{ElementId}-title";

    private string DescriptionId => $"{ElementId}-description";

    private string ProgressText => ShadcnLocalizer.Format("Step {0} of {1}", CurrentIndex + 1, Steps.Count);

    private string NextLabel => IsLastStep
        ? DoneText ?? ShadcnLocalizer.Get("Done")
        : NextText ?? ShadcnLocalizer.Get("Next");

    private string PreviousLabel => PreviousText ?? ShadcnLocalizer.Get("Previous");

    private string SkipLabel => SkipText ?? ShadcnLocalizer.Get("Skip");

    private bool HasDescription =>
        CurrentStep?.Content is null && !string.IsNullOrWhiteSpace(CurrentStep?.Description);

    private string? Classes => MergeClass("cn-tour");

    private static string CardStyle => "position: fixed; left: 0; top: 0; visibility: hidden";

    private TourPlacement PlacementOf(TourStep step) =>
        step.Placement == TourPlacement.Auto ? Placement : step.Placement;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!StepIndexChanged.HasDelegate && StepIndex != _lastStepIndexParameter)
        {
            _internalIndex = ClampIndex(StepIndex);
        }

        _lastStepIndexParameter = StepIndex;

        if (!OpenChanged.HasDelegate && Open != _lastSeenOpen)
        {
            _internalOpen = Open;
        }

        _lastSeenOpen = Open;
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_disposed)
        {
            return;
        }

        if (!IsOpen || CurrentStep is null)
        {
            await UnbindAsync();
            return;
        }

        var signature = BuildSignature();
        if (_bound && string.Equals(signature, _boundSignature, StringComparison.Ordinal))
        {
            return;
        }

        await BindAsync(signature);
    }

    /// <summary>Moves to the next step, or completes the tour on the last one.</summary>
    public async Task NextAsync()
    {
        if (_disposed || !IsOpen)
        {
            return;
        }

        if (IsLastStep)
        {
            await CompleteAsync();
            return;
        }

        await MoveToAsync(CurrentIndex + 1);
    }

    /// <summary>Moves to the previous step; the first step ignores it.</summary>
    public async Task PreviousAsync()
    {
        if (_disposed || !IsOpen || CurrentIndex <= 0)
        {
            return;
        }

        await MoveToAsync(CurrentIndex - 1);
    }

    /// <summary>Closes the tour before completion and raises <see cref="Skipped"/>.</summary>
    public async Task SkipAsync()
    {
        if (_disposed || !IsOpen || !Dismissible)
        {
            return;
        }

        await SetOpenAsync(false);
        await Skipped.InvokeAsync();
    }

    /// <summary>Opens the tour at <paramref name="index"/> (0 by default).</summary>
    /// <param name="index">The zero-based step to start from.</param>
    public async Task StartAsync(int index = 0)
    {
        if (_disposed || Steps.Count == 0)
        {
            return;
        }

        _internalIndex = ClampIndex(index);
        _missingSelector = null;
        await SetOpenAsync(true);
    }

    /// <summary>
    /// Called by <c>dp-tour.js</c> for Escape and the arrow keys.
    /// </summary>
    /// <param name="key">The keyboard key, for example <c>Escape</c> or <c>ArrowRight</c>.</param>
    [JSInvokable]
    public Task OnShortcutAsync(string? key) => key switch
    {
        "Escape" => SkipAsync(),
        "ArrowRight" or "ArrowDown" or "PageDown" => NextAsync(),
        "ArrowLeft" or "ArrowUp" or "PageUp" => PreviousAsync(),
        _ => Task.CompletedTask,
    };

    /// <summary>Called by <c>dp-tour.js</c> when a pointer press lands outside the card.</summary>
    [JSInvokable]
    public Task OnOutsideClickAsync() => SkipAsync();

    /// <summary>
    /// Called by <c>dp-tour.js</c> when the step selector does not resolve. The card stays usable
    /// (centred by the module), and the root exposes <c>data-target-missing="true"</c>.
    /// </summary>
    /// <param name="selector">The selector that could not be resolved, or <c>null</c>.</param>
    [JSInvokable]
    public async Task OnTargetMissingAsync(string? selector)
    {
        if (_disposed)
        {
            return;
        }

        _missingSelector = selector;
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await UnbindAsync();
        _self?.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task MoveToAsync(int target)
    {
        var clamped = ClampIndex(target);
        if (clamped == CurrentIndex)
        {
            return;
        }

        var current = CurrentStep;
        if (current?.AfterStep is not null)
        {
            await current.AfterStep(current);
        }

        var next = Steps[clamped];
        if (next.BeforeStep is not null)
        {
            await next.BeforeStep(next);
        }

        _internalIndex = clamped;
        _missingSelector = null;
        await InvokeAsync(StateHasChanged);
        await StepIndexChanged.InvokeAsync(clamped);
        await StepChanged.InvokeAsync(next);
    }

    private async Task CompleteAsync()
    {
        var current = CurrentStep;
        if (current?.AfterStep is not null)
        {
            await current.AfterStep(current);
        }

        await SetOpenAsync(false);
        await Completed.InvokeAsync();
    }

    private async Task SetOpenAsync(bool value)
    {
        _internalOpen = value;
        if (!value)
        {
            _missingSelector = null;
        }

        if (OpenChanged.HasDelegate)
        {
            Open = value;
        }

        await InvokeAsync(StateHasChanged);
        await OpenChanged.InvokeAsync(value);
    }

    private int ClampIndex(int index) =>
        Steps.Count == 0 ? 0 : Math.Clamp(index, 0, Steps.Count - 1);

    private async Task BindAsync(string signature)
    {
        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            object? overlay = ShowOverlay ? _overlay : null;
            await ShadcnJs.InvokeVoidAsync(_module, "bindTour", _card, overlay, _self, new
            {
                index = CurrentIndex,
                dismissible = Dismissible,
                overlay = ShowOverlay,
                steps = Steps.Select(step => new
                {
                    selector = step.EffectiveSelector,
                    placement = PlacementOf(step).ToDataValue(),
                    padding = Math.Max(0, step.HighlightPadding),
                    disableInteraction = step.DisableInteraction,
                }).ToArray(),
            });

            _bound = true;
            _boundSignature = signature;
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
            _bound = false;
        }
    }

    private async Task UnbindAsync()
    {
        if (!_bound || _module is null)
        {
            _bound = false;
            _boundSignature = null;
            return;
        }

        _bound = false;
        _boundSignature = null;

        try
        {
            await ShadcnJs.InvokeVoidAsync(_module, "unbindTour", _card);
        }
        catch (Exception exception) when (IsInteropFailure(exception))
        {
        }
    }

    private string BuildSignature()
    {
        var parts = new List<string>
        {
            CurrentIndex.ToString(CultureInfo.InvariantCulture),
            Dismissible ? "1" : "0",
            ShowOverlay ? "1" : "0",
            Placement.ToDataValue(),
        };

        foreach (var step in Steps)
        {
            parts.Add(step.EffectiveSelector ?? string.Empty);
            parts.Add(PlacementOf(step).ToDataValue());
            parts.Add(step.HighlightPadding.ToString(CultureInfo.InvariantCulture));
            parts.Add(step.DisableInteraction ? "1" : "0");
        }

        return string.Join('|', parts);
    }

    private static bool IsInteropFailure(Exception exception) =>
        exception is JSException
            or InvalidOperationException
            or JSDisconnectedException
            or ObjectDisposedException
            or NotSupportedException;
}
