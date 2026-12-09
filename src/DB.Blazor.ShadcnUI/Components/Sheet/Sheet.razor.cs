using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Sheet : ShadcnModalRoot
{
    /// <summary>Matches the preset's <c>duration-200</c> exit.</summary>
    protected override int CloseAnimationMilliseconds => 200;
}
