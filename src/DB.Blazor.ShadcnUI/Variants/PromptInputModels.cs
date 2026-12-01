using System.Globalization;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// One attachment of a <see cref="PromptInput"/>: the file metadata the composer shows and the
/// payload it hands to the submit callback.
/// </summary>
/// <remarks>
/// The record is immutable on purpose: add/remove operations replace the list instead of mutating
/// an item, so a consumer that binds <see cref="PromptInput.Attachments"/> sees one
/// <see cref="PromptInput.AttachmentsChanged"/> call per edit.
/// </remarks>
public sealed record PromptAttachment
{
    /// <summary>A stable identifier, rendered as <c>data-id</c> on the chip.</summary>
    public required string Id { get; init; }

    /// <summary>The file name shown by the chip.</summary>
    public required string Name { get; init; }

    /// <summary>The size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>The MIME type the browser reported, when there is one.</summary>
    public string? ContentType { get; init; }

    /// <summary>An optional image preview URL (the source's <c>previewUrl</c>).</summary>
    public string? PreviewUrl { get; init; }

    /// <summary>The file content, read up to the composer's <see cref="PromptInput.MaxFileSize"/>.</summary>
    public byte[]? Data { get; init; }

    /// <summary>The size rendered with a binary unit suffix (<c>18 KB</c>, <c>2.4 MB</c>).</summary>
    public string SizeLabel => FileUploadItem.FormatSize(Size);

    /// <summary>Creates an attachment with a fresh identifier.</summary>
    /// <param name="name">The file name.</param>
    /// <param name="size">The size in bytes.</param>
    /// <param name="contentType">The MIME type, when known.</param>
    /// <param name="previewUrl">An optional preview URL.</param>
    /// <param name="data">The file content, when it was read.</param>
    public static PromptAttachment Create(
        string name,
        long size = 0,
        string? contentType = null,
        string? previewUrl = null,
        byte[]? data = null) =>
        new()
        {
            Id = Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture),
            Name = name,
            Size = size,
            ContentType = contentType,
            PreviewUrl = previewUrl,
            Data = data,
        };
}

/// <summary>
/// The payload of <see cref="PromptInput.Submitted"/>: the text and the attachments that were
/// present when the composer was submitted.
/// </summary>
/// <param name="Text">The textarea value, unchanged.</param>
/// <param name="Attachments">The attachments at submit time; empty when there were none.</param>
public sealed record PromptSubmit(string? Text, IReadOnlyList<PromptAttachment> Attachments)
{
    /// <summary>True when the composer had neither text nor attachments.</summary>
    public bool IsEmpty => string.IsNullOrWhiteSpace(Text) && Attachments.Count == 0;
}

/// <summary>Why a <see cref="PromptInput"/> refused a file.</summary>
public enum PromptInputRejectionReason
{
    /// <summary>The file is larger than <see cref="PromptInput.MaxFileSize"/>.</summary>
    TooLarge,

    /// <summary>Adding the file would exceed <see cref="PromptInput.MaxFileCount"/>.</summary>
    TooMany,

    /// <summary>The browser could not read the file.</summary>
    Unreadable,
}

/// <summary>One file the composer refused, reported through <see cref="PromptInput.Rejected"/>.</summary>
/// <param name="FileName">The name of the refused file.</param>
/// <param name="Reason">Why it was refused.</param>
/// <param name="Message">A ready-to-show English sentence (the consumer may localize its own).</param>
public sealed record PromptInputRejection(
    string FileName,
    PromptInputRejectionReason Reason,
    string Message);
