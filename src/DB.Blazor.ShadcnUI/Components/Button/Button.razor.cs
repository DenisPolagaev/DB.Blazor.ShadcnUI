using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Button</c>. Renders <c>&lt;button data-slot="button"&gt;</c> with the shadcn
/// variant/size class list, or an <c>&lt;a&gt;</c> with the same class list when
/// <see cref="Href"/> is set.
/// </summary>
public partial class Button : ShadcnPart
{
    /// <summary>Visual variant, <c>default</c> out of the box.</summary>
    [Parameter]
    public ButtonVariant Variant { get; set; } = ButtonVariant.Default;

    /// <summary>Control size, <c>default</c> out of the box.</summary>
    [Parameter]
    public ButtonSize Size { get; set; } = ButtonSize.Default;

    /// <summary>Native <c>type</c>; <c>button</c> by default so a form is never submitted by accident.</summary>
    [Parameter]
    public string Type { get; set; } = "button";

    /// <summary>The rendered <c>data-slot</c>, <c>button</c> by default (compositions override it).</summary>
    [Parameter]
    public string DataSlot { get; set; } = "button";

    /// <summary>Disables the native button (<c>disabled</c> + the shadcn disabled classes).</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Marks the button as busy: renders a <see cref="Spinner"/> before the content, disables the
    /// control and sets <c>aria-busy</c>. The action itself is the consumer's to run.
    /// </summary>
    [Parameter]
    public bool Loading { get; set; }

    /// <summary>
    /// Text rendered while <see cref="Loading"/> is on, replacing <c>ChildContent</c> (for example
    /// "Saving…"). <see langword="null"/> keeps the original content next to the spinner.
    /// </summary>
    [Parameter]
    public string? LoadingText { get; set; }

    /// <summary>
    /// Custom busy indicator rendered while <see cref="Loading"/> is on; <see langword="null"/>
    /// renders the default <see cref="Spinner"/>.
    /// </summary>
    [Parameter]
    public RenderFragment? LoadingIcon { get; set; }

    /// <summary>
    /// Renders an <c>&lt;a&gt;</c> with the button class list instead of the <c>&lt;button&gt;</c>
    /// (React's <c>asChild</c> link, which the shadcn docs render by hand with
    /// <c>buttonVariants()</c>). <see langword="null"/> keeps the native button.
    /// </summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>Renders the link branch as a Blazor <c>NavLink</c> that applies <see cref="ActiveClass"/> on the current route.</summary>
    [Parameter]
    public bool NavLink { get; set; }

    /// <summary>The class <c>NavLink</c> adds while its route matches; <c>"active"</c> by default.</summary>
    [Parameter]
    public string? ActiveClass { get; set; } = "active";

    /// <summary>How <c>NavLink</c> matches the current route; prefix matching by default.</summary>
    [Parameter]
    public NavLinkMatch Match { get; set; } = NavLinkMatch.Prefix;

    /// <summary>
    /// Replaces the component's own root element with an arbitrary element or component while
    /// keeping its classes, state attributes and event options available through the slot context.
    /// </summary>
    [Parameter]
    public RenderFragment<ShadcnSlotContext>? SlotTemplate { get; set; }

    /// <summary>Native <c>target</c> of the link; rendered only when <see cref="Href"/> is set.</summary>
    [Parameter]
    public string? Target { get; set; }

    /// <summary>Native <c>rel</c> of the link; rendered only when <see cref="Href"/> is set.</summary>
    [Parameter]
    public string? Rel { get; set; }

    /// <summary>Click handler.</summary>
    [Parameter]
    public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "button";

    /// <summary>
    /// The control cannot be used: it is disabled or busy. The native button gets the
    /// <c>disabled</c> attribute; the link gets <c>aria-disabled</c>, <c>tabindex="-1"</c> and a
    /// cancelled click, because an anchor has no disabled state.
    /// </summary>
    private bool Blocked => Disabled || Loading;

    /// <summary>
    /// The element content: the busy indicator, then either the original content or
    /// <see cref="LoadingText"/>. Shared by the button and the link branch so the two cannot drift.
    /// </summary>
    private RenderFragment Content => builder =>
    {
        if (!Loading)
        {
            builder.AddContent(0, ChildContent);
            return;
        }

        builder.AddContent(1, LoadingIcon ?? DefaultLoadingIcon);
        if (LoadingText is null)
        {
            builder.AddContent(2, ChildContent);
            return;
        }

        builder.OpenElement(3, "span");
        builder.AddAttribute(4, "data-slot", "button-loading-text");
        builder.AddContent(5, LoadingText);
        builder.CloseElement();
    };

    /// <summary>
    /// Runs <see cref="OnClick"/> unless the control is blocked. A disabled native button never
    /// fires anyway; the link branch also cancels the navigation, so the handler must not run.
    /// </summary>
    private Task HandleClickAsync(Microsoft.AspNetCore.Components.Web.MouseEventArgs args) =>
        Blocked ? Task.CompletedTask : OnClick.InvokeAsync(args);

    /// <summary>The default busy indicator rendered while <see cref="Loading"/> is on.</summary>
    private static readonly RenderFragment DefaultLoadingIcon = builder =>
    {
        builder.OpenComponent<Spinner>(0);
        builder.CloseComponent();
    };

    private ShadcnSlotContext Slot => ShadcnSlotContext.Create(
        Classes,
        Style,
        DataSlot,
        [
            ("data-variant", Variant.ToDataValue()),
            ("data-size", Size.ToDataValue()),
            ("data-loading", Loading ? "true" : "false"),
            ("type", Type),
        ],
        Href,
        Target,
        Rel,
        disabled: Blocked);

    private string? Classes => MergeClass(ButtonVariants.Get(Variant, Size));

    private IReadOnlyDictionary<string, object> RootAttributes(bool link) =>
        BuildRootAttributes(
            ("data-slot", DataSlot),
            ("data-variant", Variant.ToDataValue()),
            ("data-size", Size.ToDataValue()),
            ("data-loading", Loading ? "true" : null),
            ("aria-busy", Loading ? "true" : null),
            ("aria-disabled", link && Blocked ? "true" : null),
            ("tabindex", link && Blocked ? "-1" : null),
            ("class", Classes),
            ("style", Style));
}
