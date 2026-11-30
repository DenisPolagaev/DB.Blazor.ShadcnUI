using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// Base of the inline SVG icons the components use internally. The glyph is resolved through
/// <see cref="ShadcnIconData"/> for the library selected by an <see cref="Components.IconLibraryProvider"/>
/// (Lucide by default), so the same component markup renders any of the five sets shadcn/ui offers.
/// </summary>
public abstract class ShadcnIcon : ComponentBase
{
    /// <summary>The glyph this component renders.</summary>
    protected abstract ShadcnGlyph Glyph { get; }

    /// <summary>The selected library (a provider higher in the tree), Lucide when none is set.</summary>
    [CascadingParameter]
    private ShadcnIconContext? IconContext { get; set; }

    /// <summary>The library in effect for this icon.</summary>
    protected ShadcnIconLibrary Library => IconContext?.Library ?? ShadcnIconLibrary.Lucide;

    /// <summary>The source data of <see cref="Glyph"/> in the selected library.</summary>
    protected ShadcnGlyphData GlyphData => ShadcnIconData.Get(Library, Glyph);

    /// <summary>The <c>width</c>/<c>height</c> to render: <see cref="Size"/> or the library's default.</summary>
    protected string IconSize => Size ?? ShadcnIconData.DefaultSize(Library);

    /// <summary>
    /// The class list: the classes the upstream renderer always adds (<c>lucide lucide-x</c>,
    /// <c>tabler-icon tabler-icon-x</c>, <c>remixicon</c>) plus <see cref="Class"/>.
    /// </summary>
    protected string? IconClass
    {
        get
        {
            var libraryClass = ShadcnIconData.ClassName(Library, Glyph);
            if (string.IsNullOrEmpty(libraryClass))
            {
                return Class;
            }

            return string.IsNullOrEmpty(Class) ? libraryClass : $"{libraryClass} {Class}";
        }
    }

    /// <summary>Icon classes - a size utility such as <c>size-4</c> is what shadcn passes.</summary>
    [Parameter]
    public string? Class { get; set; }

    /// <summary>
    /// The <c>width</c>/<c>height</c> of the SVG, like the <c>size</c> prop of the upstream icon
    /// packages. Defaults to <c>24</c> (or <c>1em</c> for Phosphor).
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

/// <summary>The icon library selected for a subtree.</summary>
/// <param name="Library">The library the icon components resolve their glyphs from.</param>
public sealed record ShadcnIconContext(ShadcnIconLibrary Library);
