using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>Button</c>. Renders <c>&lt;button data-slot="button"&gt;</c> with the shadcn
/// variant/size class list.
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

    /// <summary>Click handler.</summary>
    [Parameter]
    public EventCallback<Microsoft.AspNetCore.Components.Web.MouseEventArgs> OnClick { get; set; }

    /// <inheritdoc />
    protected override string SlotName => "button";

    /// <summary>The default busy indicator rendered while <see cref="Loading"/> is on.</summary>
    private static readonly RenderFragment DefaultLoadingIcon = builder =>
    {
        builder.OpenComponent<Spinner>(0);
        builder.CloseComponent();
    };

    private string? Classes => MergeClass(ButtonVariants.Get(Variant, Size));
}
