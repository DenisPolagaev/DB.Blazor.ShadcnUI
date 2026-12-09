using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class IconLibraryProvider
{
    /// <summary>The built-in library every icon below this provider renders; <see cref="Set"/> wins when both are set.</summary>
    [Parameter] public ShadcnIconLibrary? Library { get; set; }

    /// <summary>
    /// A custom icon set every icon below this provider renders: any <see cref="IShadcnIconSet"/>, for
    /// an icon package the five built-in libraries do not cover.
    /// </summary>
    [Parameter] public IShadcnIconSet? Set { get; set; }

    /// <summary>The provider content.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    [CascadingParameter] private ShadcnIconContext? Parent { get; set; }

    private ShadcnIconContext? _context;

    /// <summary>The resolved set: this provider's set, then its library, then the parent's, then Lucide.</summary>
    private IShadcnIconSet Effective => Set
        ?? (Library is { } library ? ShadcnBuiltInIconSet.For(library) : Parent?.Set ?? ShadcnBuiltInIconSet.Lucide);

    /// <summary>A stable context instance per set so the cascade only notifies on real changes.</summary>
    private ShadcnIconContext Context
    {
        get
        {
            if (_context is null || !ReferenceEquals(_context.Set, Effective))
            {
                _context = new ShadcnIconContext(Effective);
            }

            return _context;
        }
    }
}
