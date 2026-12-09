using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CarouselItem : ShadcnComponent
{
    [CascadingParameter] private Carousel? Owner { get; set; }

    /// <summary>The slide content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <inheritdoc />
    protected override void OnInitialized() => Owner?.Register(this);

    /// <inheritdoc />
    public void Dispose() => Owner?.Unregister(this);

    private string? Classes => MergeClass(CarouselVariants.Item(
        Owner?.Orientation ?? ShadcnOrientation.Horizontal,
        Owner?.Align ?? CarouselAlign.Start,
        Owner?.DragFree != true));
}
