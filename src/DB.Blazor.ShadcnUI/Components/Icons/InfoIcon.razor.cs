using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class InfoIcon : ShadcnIconBase
{
    /// <inheritdoc />
    protected override ShadcnGlyph? Glyph => ShadcnGlyph.Info;
}
