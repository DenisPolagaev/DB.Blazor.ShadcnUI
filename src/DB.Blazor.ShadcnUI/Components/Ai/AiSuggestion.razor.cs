using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A row of short prompts the person can send in one click. Each suggestion is a
/// <see cref="Button"/> with the prompt as its label; selecting one raises
/// <see cref="OnSelect"/> with that label.
/// </summary>
public partial class AiSuggestion : ShadcnPart
{
    /// <summary>The prompts, in display order. The label is also the value reported on selection.</summary>
    [Parameter]
    public IReadOnlyList<string>? Suggestions { get; set; }

    /// <summary>Raised with the label of the clicked suggestion.</summary>
    [Parameter]
    public EventCallback<string> OnSelect { get; set; }

    /// <summary>
    /// Accessible name of the row. When <see langword="null"/> the localized "Suggestions" string
    /// is used.
    /// </summary>
    [Parameter]
    public string? AriaLabel { get; set; }

    /// <summary>Disables every suggestion, for example while a reply streams.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    private string EffectiveLabel => AriaLabel ?? ShadcnLocalizer.Get("Suggestions");

    private string? Classes => MergeClass(
        "flex w-full scroll-fade-x scrollbar-none gap-2 overflow-x-auto overscroll-x-contain");

    private Task SelectAsync(string suggestion) => OnSelect.InvokeAsync(suggestion);
}
