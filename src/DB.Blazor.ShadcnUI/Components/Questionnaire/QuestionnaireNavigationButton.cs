using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Shared base of the four questionnaire navigation buttons. Each one is a real
/// <see cref="Button"/> — so it carries the <c>buttonVariants</c> class list and the
/// <c>data-slot</c>/<c>data-size</c>/<c>data-variant</c> contract — plus the upstream visibility
/// state (invisible buttons are <c>hidden</c> and <c>inert</c>, like the primitive).
/// </summary>
public abstract class QuestionnaireNavigationButton : ShadcnComponent, IDisposable
{
    [CascadingParameter]
    public Questionnaire? Root { get; set; }

    /// <summary>Button variant, forwarded to <see cref="Button"/>; each part has its own default.</summary>
    /// <remarks>
    /// Nullable so a part can supply <see cref="DefaultVariant"/> without a computed parameter
    /// property (Blazor requires <c>[Parameter]</c> properties to be auto-properties, BL0007).
    /// </remarks>
    [Parameter]
    public ButtonVariant? Variant { get; set; }

    /// <summary>The variant actually forwarded: the consumer's value or the part's default.</summary>
    public ButtonVariant EffectiveVariant => Variant ?? DefaultVariant;

    /// <summary>The variant used when the consumer does not supply one.</summary>
    protected virtual ButtonVariant DefaultVariant => ButtonVariant.Default;

    /// <summary>Button size, forwarded to <see cref="Button"/>.</summary>
    [Parameter]
    public ButtonSize Size { get; set; } = ButtonSize.Default;

    /// <summary>Disables the button.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Consumer click handler, run before the navigation action.</summary>
    [Parameter]
    public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>Button content; falls back to the default label.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Whether the primitive would render the button visible.</summary>
    protected abstract bool Visible { get; }

    /// <summary>The <c>data-slot</c> of the button.</summary>
    protected abstract string Slot { get; }

    /// <summary>The placement classes of the button inside <see cref="QuestionnaireActions"/>.</summary>
    protected abstract string LayoutClasses { get; }

    /// <summary>The label used when the consumer passes no child content.</summary>
    protected abstract string DefaultLabel { get; }

    /// <summary>The navigation action the primitive attaches to the click.</summary>
    protected abstract Task NavigateAsync();

    /// <summary>The native button type.</summary>
    protected virtual string Type => "button";

    /// <summary>The keyboard shortcut the primitive advertises for the button.</summary>
    protected virtual string? KeyboardShortcut => null;

    /// <summary>The merged class list of the button.</summary>
    protected string? Classes => MergeClass(LayoutClasses);

    /// <summary>The rendered label.</summary>
    protected RenderFragment Content => ChildContent ?? (RenderFragment)(builder => builder.AddContent(0, DefaultLabel));

    /// <summary><c>aria-keyshortcuts</c>, only for a visible, enabled button.</summary>
    protected string? AriaKeyShortcuts => Visible && !Disabled ? KeyboardShortcut : null;

    /// <summary><c>aria-hidden</c> when the primitive would hide the button.</summary>
    protected string? AriaHidden => Visible ? null : "true";

    /// <summary><c>tabindex</c>, removed from the tab order when hidden.</summary>
    protected string? TabIndex => Visible ? null : "-1";

    /// <summary><c>data-visible</c> render state.</summary>
    protected string? DataVisible => Visible ? "" : null;

    /// <summary><c>data-hidden</c> render state.</summary>
    protected string? DataHidden => Visible ? null : "";

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Root is not null)
        {
            Root.Changed += OnRootChanged;
        }
    }

    private void OnRootChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Runs the consumer click handler and then the navigation action.</summary>
    protected async Task HandleClickAsync(MouseEventArgs args)
    {
        if (Disabled)
        {
            return;
        }

        await OnClick.InvokeAsync(args);
        await NavigateAsync();
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Root is not null)
        {
            Root.Changed -= OnRootChanged;
        }

        GC.SuppressFinalize(this);
    }
}
