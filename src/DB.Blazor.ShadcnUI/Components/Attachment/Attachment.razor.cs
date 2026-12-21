using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class Attachment : ShadcnPart
{
    /// <summary>The rendered <c>data-slot</c>, <c>attachment</c> by default (FileUpload renders its rows as attachment parts with <c>file-upload-item</c>).</summary>
    [Parameter] public string DataSlot { get; set; } = "attachment";

    /// <summary>Overrides the <c>data-status</c> value (FileUpload uses its own pending/uploading/complete/error names).</summary>
    [Parameter] public string? DataStatus { get; set; }

    /// <summary><c>idle</c>, <c>uploading</c>, <c>processing</c>, <c>error</c> or <c>done</c>.</summary>
    [Parameter] public AttachmentState State { get; set; } = AttachmentState.Done;

    /// <summary><c>default</c>, <c>sm</c> or <c>xs</c>.</summary>
    [Parameter] public AttachmentSize Size { get; set; } = AttachmentSize.Default;

    /// <summary><c>horizontal</c> or <c>vertical</c>.</summary>
    [Parameter] public ShadcnOrientation Orientation { get; set; } = ShadcnOrientation.Horizontal;

    /// <summary>
    /// Lifecycle of the attachment's transfer: renders <c>data-status</c> and <c>aria-busy="true"</c>
    /// while <see cref="AiPartStatus.Running"/>. Independent of <see cref="State"/>, which is the
    /// shadcn/ui <c>data-state</c>.
    /// </summary>
    [Parameter] public AiPartStatus? Status { get; set; }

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
