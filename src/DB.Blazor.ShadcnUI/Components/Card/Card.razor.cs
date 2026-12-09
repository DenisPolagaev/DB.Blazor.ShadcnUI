using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Card : ShadcnPart
{
    /// <summary>Card padding density (<c>default</c> or <c>sm</c>).</summary>
    [Parameter] public CardSize Size { get; set; } = CardSize.Default;

    private string? Classes => MergeClass("cn-card group/card flex flex-col");
}
