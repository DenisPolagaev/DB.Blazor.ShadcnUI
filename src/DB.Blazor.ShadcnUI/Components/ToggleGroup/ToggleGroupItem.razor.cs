using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class ToggleGroupItem<TItem> : ShadcnComponent
{
    [CascadingParameter] private ToggleGroup<TItem>? Group { get; set; }

    /// <summary>The value this item represents.</summary>
    [Parameter] public TItem? Value { get; set; }

    /// <summary>Disables this item.</summary>
    [Parameter] public bool Disabled { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private bool Pressed => Group?.IsPressed(Value) ?? false;

    private string VariantValue => (Group?.Variant ?? ToggleVariant.Default).ToDataValue();

    private string SizeValue => (Group?.Size ?? ToggleSize.Default).ToDataValue();

    private async Task HandleClickAsync()
    {
        if (Disabled || (Group?.Disabled ?? false) || Group is null)
        {
            return;
        }

        await Group.ToggleAsync(Value);
    }

    private string? Classes => MergeClass(Cx(ToggleVariants.Get(Group?.Variant ?? ToggleVariant.Default, Group?.Size ?? ToggleSize.Default), "cn-toggle-group-item shrink-0 focus:z-10 focus-visible:z-10", "group-data-horizontal/toggle-group:data-[spacing=0]:data-[variant=outline]:border-l-0 group-data-vertical/toggle-group:data-[spacing=0]:data-[variant=outline]:border-t-0 group-data-horizontal/toggle-group:data-[spacing=0]:data-[variant=outline]:first:border-l group-data-vertical/toggle-group:data-[spacing=0]:data-[variant=outline]:first:border-t"));
}
