using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CarouselPrevious : ShadcnComponent
{
    [CascadingParameter] private Carousel? Owner { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        if (Owner is not null)
        {
            Owner.StateChanged += OnOwnerStateChanged;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (Owner is not null)
        {
            Owner.StateChanged -= OnOwnerStateChanged;
        }

        GC.SuppressFinalize(this);
    }

    private void OnOwnerStateChanged() => _ = InvokeAsync(StateHasChanged);

    /// <summary>Button variant, <c>outline</c> by default.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Outline;

    /// <summary>Button size, <c>icon-sm</c> by default.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.IconSm;

    /// <summary>
    /// Forces the native <c>disabled</c> state; when <c>null</c> (the default) the button is
    /// disabled exactly while the module reports that there is no previous slide.
    /// </summary>
    [Parameter] public bool? Disabled { get; set; }

    /// <summary>
    /// Optional accessible name of the previous control. When <c>null</c> (the default) the
    /// localized visible-only "Previous slide" text inside the button names it.
    /// </summary>
    [Parameter] public string? AriaLabel { get; set; }

    private bool IsDisabled => Disabled ?? (Owner?.CanScrollPrev != true);

    private string? Classes => MergeClass(
        CarouselVariants.Previous(Owner?.Orientation ?? ShadcnOrientation.Horizontal));

    private Task HandleClickAsync() => Owner is null ? Task.CompletedTask : Owner.ScrollPrevAsync();
}
