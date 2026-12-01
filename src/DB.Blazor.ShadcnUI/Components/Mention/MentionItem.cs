namespace DB.Blazor.ShadcnUI.Components;

/// <summary>One suggestion of a <see cref="Mention"/> dropdown.</summary>
public sealed class MentionItem
{
    /// <summary>Stable identifier reported through <see cref="Mention.SelectedItemIds"/>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The text inserted after the trigger.</summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>Optional secondary line rendered under the label.</summary>
    public string? Description { get; set; }

    /// <summary>Optional avatar: a <see cref="Microsoft.AspNetCore.Components.RenderFragment"/>, an image URL or text.</summary>
    public object? Avatar { get; set; }

    /// <summary>Optional icon: a <see cref="Microsoft.AspNetCore.Components.RenderFragment"/> or text.</summary>
    public object? Icon { get; set; }

    /// <summary>Disables the suggestion: it is skipped by the keyboard and cannot be clicked.</summary>
    public bool Disabled { get; set; }

    /// <summary>Consumer payload; the component never reads it.</summary>
    public object? Data { get; set; }
}
