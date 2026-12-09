using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AspectRatio : ShadcnComponent
{
    /// <summary>Width / height ratio (Radix <c>ratio</c>, 1 by default).</summary>
    [Parameter] public double Ratio { get; set; } = 1;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string RatioStyle => $"aspect-ratio: {Ratio.ToString(CultureInfo.InvariantCulture)}";
}
