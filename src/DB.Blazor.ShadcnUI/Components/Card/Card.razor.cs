using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Card : ShadcnComponent
{
    /// <summary>Card padding density (<c>default</c> or <c>sm</c>).</summary>
    [Parameter] public CardSize Size { get; set; } = CardSize.Default;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass("cn-card group/card flex flex-col");
}
