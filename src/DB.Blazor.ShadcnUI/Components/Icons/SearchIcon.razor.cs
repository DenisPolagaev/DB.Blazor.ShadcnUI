using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class SearchIcon : ShadcnIconBase
{
    /// <inheritdoc />
    protected override ShadcnGlyph? Glyph => ShadcnGlyph.Search;
}
