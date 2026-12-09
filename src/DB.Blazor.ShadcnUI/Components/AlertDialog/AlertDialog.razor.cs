using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AlertDialog : ShadcnModalRoot
{
    /// <summary>Matches the preset's <c>duration-100</c> exit.</summary>
    protected override int CloseAnimationMilliseconds => 100;
}
