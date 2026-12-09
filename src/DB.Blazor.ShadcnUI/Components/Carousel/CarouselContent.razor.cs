using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CarouselContent : ShadcnComponent
{
    [CascadingParameter] private Carousel? Owner { get; set; }

    /// <summary>The <see cref="CarouselItem"/> slides.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private ElementReference _viewport;

    private static string ViewportClasses => CarouselVariants.Viewport;

    private string? Classes => MergeClass(CarouselVariants.Content(Owner?.Orientation ?? ShadcnOrientation.Horizontal));

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (Owner is not null)
        {
            // The viewport reference only exists once the div is in the DOM; handing it to the root
            // here (instead of from the root's own OnAfterRender) keeps the bind order independent
            // of the parent/child lifecycle order.
            await Owner.AttachViewportAsync(_viewport);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (Owner is not null)
        {
            await Owner.UnbindViewportAsync(_viewport);
        }
    }
}
