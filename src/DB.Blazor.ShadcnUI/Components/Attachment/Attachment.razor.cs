using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Attachment : ShadcnComponent
{
    /// <summary><c>idle</c>, <c>uploading</c>, <c>processing</c>, <c>error</c> or <c>done</c>.</summary>
    [Parameter] public AttachmentState State { get; set; } = AttachmentState.Done;

    /// <summary><c>default</c>, <c>sm</c> or <c>xs</c>.</summary>
    [Parameter] public AttachmentSize Size { get; set; } = AttachmentSize.Default;

    /// <summary><c>horizontal</c> or <c>vertical</c>.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string StateName => State switch
    {
        AttachmentState.Idle => "idle",
        AttachmentState.Uploading => "uploading",
        AttachmentState.Processing => "processing",
        AttachmentState.Error => "error",
        _ => "done",
    };

    private string SizeName => Size switch
    {
        AttachmentSize.Sm => "sm",
        AttachmentSize.Xs => "xs",
        _ => "default",
    };

    private string? Classes => MergeClass(AttachmentVariants.Get(Size, Orientation));
}
