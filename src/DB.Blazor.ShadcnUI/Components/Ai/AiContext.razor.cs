using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// Shows how much of the model's context window the conversation has used. The root is a
/// <see cref="HoverCard"/> on a Button with the percentage; the card holds a
/// <see cref="Progress"/> bar and the token rows of <see cref="Items"/>.
/// </summary>
public partial class AiContext : ShadcnPart
{
    /// <summary>The number of used tokens; when omitted it is the sum of <see cref="Items"/>.</summary>
    [Parameter]
    public int? UsedTokens { get; set; }

    /// <summary>The model's context window in tokens.</summary>
    [Parameter]
    public int Limit { get; set; } = 128_000;

    /// <summary>Per-kind token rows shown in the card, for example Input, Output and Reasoning.</summary>
    [Parameter]
    public IReadOnlyList<AiContextItem>? Items { get; set; }

    /// <summary>Card and progress label; <see langword="null"/> uses the localized "Context".</summary>
    [Parameter]
    public string? Label { get; set; }

    private string LabelText => Label ?? ShadcnLocalizer.Get("Context");

    private int UsedTokensValue => UsedTokens ?? Items?.Sum(item => item.Tokens) ?? 0;

    private int Percent => Limit <= 0
        ? 0
        : Math.Clamp((int)Math.Round(UsedTokensValue / (double)Limit * 100d), 0, 100);

    private string? Classes => MergeClass("inline-flex shrink-0 items-center");

    /// <summary>Formats a token count as <c>8.4k</c>, the same short form the docs demo prints.</summary>
    private static string FormatTokens(int value) => value < 1000
        ? value.ToString(ShadcnLocalizer.CurrentCulture)
        : (value / 1000d).ToString("0.#", ShadcnLocalizer.CurrentCulture) + "k";
}
