using System.Globalization;
using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AspectRatio : ShadcnPart
{
    /// <summary>Width / height ratio (Radix <c>ratio</c>, 1 by default).</summary>
    [Parameter] public double Ratio { get; set; } = 1;

    private string RatioStyle => $"aspect-ratio: {Ratio.ToString(CultureInfo.InvariantCulture)}";
}
