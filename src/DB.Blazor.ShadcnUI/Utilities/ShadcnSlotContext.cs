using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The props a component would have rendered on its own root element, handed to a
/// <c>SlotTemplate</c> so the consumer can render an arbitrary element or component instead
/// (the Blazor counterpart of Radix's <c>asChild</c>).
/// </summary>
/// <remarks>
/// <para>
/// A slot template replaces the component's wrapper element: use <see cref="Class"/>,
/// <see cref="Style"/> and <see cref="Attributes"/> on the element the template renders (for
/// example a <c>NavLink</c>). The attributes dictionary already contains <c>data-slot</c>,
/// the component's state attributes and any unmatched attributes passed by the consumer.
/// </para>
/// <para>
/// Components that already have a typed link/button mode (<c>Href</c>, <c>NavLink</c>,
/// <c>Button</c>) can be used without a template; <c>SlotTemplate</c> is for arbitrary
/// elements and third-party components.
/// </para>
/// </remarks>
public sealed class ShadcnSlotContext
{
    /// <summary>Creates a slot context.</summary>
    /// <param name="class">The merged class list the default root would carry.</param>
    /// <param name="style">The inline style the default root would carry.</param>
    /// <param name="dataSlot">The <c>data-slot</c> value of the component.</param>
    /// <param name="attributes">Additional attributes to splat onto the slot element.</param>
    /// <param name="href">Link target when the component has a link mode.</param>
    /// <param name="target">Link target frame when the component has a link mode.</param>
    /// <param name="rel">Link relationship when the component has a link mode.</param>
    /// <param name="role">The ARIA role the default element would carry.</param>
    /// <param name="disabled">Whether the slot represents a disabled control.</param>
    /// <param name="active">Whether the slot represents the active/current item.</param>
    public ShadcnSlotContext(
        string? @class = null,
        string? style = null,
        string? dataSlot = null,
        IReadOnlyDictionary<string, object>? attributes = null,
        string? href = null,
        string? target = null,
        string? rel = null,
        string? role = null,
        bool disabled = false,
        bool active = false)
    {
        Class = @class;
        Style = style;
        DataSlot = dataSlot;
        Href = href;
        Target = target;
        Rel = rel;
        Role = role;
        Disabled = disabled;
        Active = active;

        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        if (attributes is not null)
        {
            foreach (var pair in attributes)
            {
                values[pair.Key] = pair.Value;
            }
        }

        if (dataSlot is not null)
        {
            values["data-slot"] = dataSlot;
        }

        if (disabled)
        {
            values["aria-disabled"] = "true";
        }

        if (active)
        {
            values["aria-current"] = "page";
        }

        Attributes = values;
    }

    /// <summary>
    /// Builds a slot context from an inline attribute list. <see langword="null"/> values are
    /// skipped, so conditional state attributes can be passed without a dictionary.
    /// </summary>
    internal static ShadcnSlotContext Create(
        string? @class,
        string? style,
        string? dataSlot,
        (string Name, object? Value)[] attributes,
        string? href = null,
        string? target = null,
        string? rel = null,
        bool disabled = false,
        bool active = false)
    {
        var values = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var (name, value) in attributes)
        {
            if (value is not null)
            {
                values[name] = value;
            }
        }

        return new ShadcnSlotContext(
            @class,
            style,
            dataSlot,
            values,
            href,
            target,
            rel,
            disabled: disabled,
            active: active);
    }

    /// <summary>The merged class list of the default root.</summary>
    public string? Class { get; }

    /// <summary>The inline style of the default root.</summary>
    public string? Style { get; }

    /// <summary>The <c>data-slot</c> marker of the component.</summary>
    public string? DataSlot { get; }

    /// <summary>Attributes to splat onto the slot element (<c>@attributes="slot.Attributes"</c>).</summary>
    public IReadOnlyDictionary<string, object> Attributes { get; }

    /// <summary>The link target, when the component has an <c>Href</c> parameter.</summary>
    public string? Href { get; }

    /// <summary>The link <c>target</c>, when the component exposes it.</summary>
    public string? Target { get; }

    /// <summary>The link <c>rel</c>, when the component exposes it.</summary>
    public string? Rel { get; }

    /// <summary>The ARIA role of the default root, when it has one.</summary>
    public string? Role { get; }

    /// <summary>True when the default control would be disabled.</summary>
    public bool Disabled { get; }

    /// <summary>True when the item is the active/current one.</summary>
    public bool Active { get; }
}
