using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the inline SVG icons. The glyph is resolved through the <see cref="IShadcnIconSet"/>
/// cascaded by the nearest <see cref="Components.IconLibraryProvider"/> (Lucide when there is none),
/// so the same markup renders any of the five sets shadcn/ui offers or a set a consumer brings.
/// </summary>
/// <remarks>
/// The <c>…Icon</c> components in <c>DB.Blazor.ShadcnUI.Components</c> name their slot through
/// <see cref="Glyph"/>; a component that inherits without a slot renders the glyph <see cref="Name"/>
/// names instead — that is what <see cref="Components.ShadcnIcon"/> does.
/// </remarks>
public abstract class ShadcnIconBase : ComponentBase
{
    private static readonly ShadcnGlyphData EmptyGlyph = new("0 0 24 24", null, null, null, null, null, string.Empty);

    /// <summary>The glyph slot this component always renders, or <see langword="null"/> to render <see cref="Name"/>.</summary>
    protected virtual ShadcnGlyph? Glyph => null;

    /// <summary>The icon set an <see cref="Components.IconLibraryProvider"/> above this icon selected.</summary>
    [CascadingParameter]
    private ShadcnIconContext? IconContext { get; set; }

    /// <summary>The set this icon resolves its glyph from; Lucide when no provider covers it.</summary>
    protected IShadcnIconSet IconSet => IconContext?.Set ?? ShadcnBuiltInIconSet.Lucide;

    /// <summary>The built-in library in effect, or Lucide when <see cref="IconSet"/> is a custom set.</summary>
    protected ShadcnIconLibrary Library => IconSet is ShadcnLibraryIconSet librarySet ? librarySet.Library : ShadcnIconLibrary.Lucide;

    /// <summary>The name the glyph is looked up by: the slot's kebab-case name, or <see cref="Name"/>.</summary>
    protected string? GlyphName => Glyph is { } glyph ? ShadcnIconData.Name(glyph) : Name;

    /// <summary>
    /// The glyph to render. A set that does not have the name falls back to Lucide, the same
    /// per-glyph fallback shadcn/ui's own documentation uses; a name no set knows renders an empty
    /// <c>&lt;svg&gt;</c>, so a typo never throws in the render tree.
    /// </summary>
    protected ShadcnGlyphData GlyphData
    {
        get
        {
            if (GlyphName is not { Length: > 0 } name)
            {
                return EmptyGlyph;
            }

            if (IconSet.TryGet(name, out var data) && !string.IsNullOrWhiteSpace(data.Markup))
            {
                return data;
            }

            return ShadcnIconNames.TryParse(name, out var slot) ? ShadcnIconData.Get(ShadcnIconLibrary.Lucide, slot) : EmptyGlyph;
        }
    }

    /// <summary>The <c>width</c>/<c>height</c> to render: <see cref="Size"/> or the set's default.</summary>
    protected string IconSize => Size ?? IconSet.DefaultSize;

    /// <summary>
    /// The class list: the classes the set always adds (<c>lucide lucide-x</c>,
    /// <c>tabler-icon tabler-icon-x</c>, <c>remixicon</c>) plus <see cref="Class"/>. A glyph the set
    /// does not have keeps the Lucide classes it falls back to.
    /// </summary>
    protected string? IconClass
    {
        get
        {
            var setClass = GlyphName is { Length: > 0 } name ? ClassNameOf(name) : null;
            if (string.IsNullOrEmpty(setClass))
            {
                return Class;
            }

            return string.IsNullOrEmpty(Class) ? setClass : $"{setClass} {Class}";
        }
    }

    private string? ClassNameOf(string name)
    {
        if (IconSet.TryGet(name, out _))
        {
            return IconSet.GetClassName(name);
        }

        return ShadcnIconNames.TryParse(name, out var slot) ? ShadcnIconData.ClassName(ShadcnIconLibrary.Lucide, slot) : null;
    }

    /// <summary>
    /// The glyph to render when <see cref="Glyph"/> is not overridden — a kebab-case slot name such as
    /// <c>chevron-down</c>, the C# name (<c>ChevronDown</c>) or either without separators.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Icon classes - a size utility such as <c>size-4</c> is what shadcn passes.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// The <c>width</c>/<c>height</c> of the SVG, like the <c>size</c> prop of the upstream icon
    /// packages. Defaults to the set's own default (<c>24</c>, or <c>1em</c> for Phosphor).
    /// </summary>
    [Parameter]
    public string? Size { get; set; }

    /// <summary>Inline style.</summary>
    [Parameter]
    public string? Style { get; set; }

    /// <summary>Any extra attribute, splatted onto the <c>&lt;svg&gt;</c>.</summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }
}

/// <summary>The icon set selected for a subtree.</summary>
/// <param name="Set">The set the icon components below resolve their glyphs from.</param>
public sealed record ShadcnIconContext(IShadcnIconSet Set)
{
    /// <summary>Cascades one of the five built-in libraries.</summary>
    /// <param name="library">The built-in library.</param>
    public ShadcnIconContext(ShadcnIconLibrary library)
        : this(ShadcnBuiltInIconSet.For(library))
    {
    }

    /// <summary>The built-in library of <see cref="Set"/>, or Lucide when the set is a custom one.</summary>
    public ShadcnIconLibrary Library => Set is ShadcnLibraryIconSet librarySet ? librarySet.Library : ShadcnIconLibrary.Lucide;
}
