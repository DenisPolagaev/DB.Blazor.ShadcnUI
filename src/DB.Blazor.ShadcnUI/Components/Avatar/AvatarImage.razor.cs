using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class AvatarImage : ShadcnComponent
{
    [CascadingParameter] private Avatar? Owner { get; set; }

    /// <summary>The image source URL.</summary>
    [Parameter] public string? Src { get; set; }

    /// <summary>The alternative text that names the image for assistive technology.</summary>
    [Parameter] public string? Alt { get; set; }

    private bool _loaded;
    private bool _failed;
    private string? _src;

    private string? Classes => MergeClass("cn-avatar-image aspect-square size-full object-cover");

    protected override void OnParametersSet()
    {
        if (string.Equals(_src, Src, StringComparison.Ordinal))
        {
            return;
        }

        _src = Src;
        _loaded = false;
        _failed = false;
        Owner?.NotifyImageReset();
    }

    private void HandleLoad()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        Owner?.NotifyImageLoaded();
    }

    private void HandleError()
    {
        _failed = true;
        Owner?.NotifyImageFailed();
    }
}
