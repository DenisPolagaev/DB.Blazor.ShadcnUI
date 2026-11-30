using System.Globalization;
using Microsoft.AspNetCore.Components.Forms;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>The lifecycle state of a <see cref="FileUploadItem"/>.</summary>
public enum FileUploadStatus
{
    /// <summary>Queued and waiting for the consumer's upload handler.</summary>
    Pending,

    /// <summary>An upload handler is running.</summary>
    Uploading,

    /// <summary>The upload finished successfully.</summary>
    Complete,

    /// <summary>The upload failed; <see cref="FileUploadItem.Error"/> carries the message.</summary>
    Error,

    /// <summary>The file was rejected by validation and is not part of the queue.</summary>
    Rejected,
}

/// <summary>Why a picked file was not added to the upload queue.</summary>
public enum FileUploadRejectionReason
{
    /// <summary>The queue already holds the maximum number of files.</summary>
    TooManyFiles,

    /// <summary>The file is larger than <see cref="FileUpload.MaxFileSize"/>.</summary>
    FileTooLarge,

    /// <summary>The file extension or MIME type is not in the accepted list.</summary>
    ExtensionNotAllowed,
}

/// <summary>One queued file and its upload state.</summary>
/// <remarks>
/// The model deliberately exposes the original <see cref="IBrowserFile"/> so a consumer can read
/// the content through <see cref="OpenReadStreamAsync"/> instead of buffering it first. A component
/// fills <see cref="Name"/>, <see cref="Size"/> and <see cref="ContentType"/> when it creates the
/// item; a consumer that builds items by hand (for an initial <c>Files</c> list) can set them too.
/// </remarks>
public sealed class FileUploadItem
{
    private Action? _progressChanged;

    /// <summary>Creates an empty item for a consumer-provided <c>Files</c> list.</summary>
    public FileUploadItem()
    {
    }

    /// <summary>Creates an item from a browser file.</summary>
    /// <param name="file">The picked file.</param>
    public FileUploadItem(IBrowserFile file)
    {
        ArgumentNullException.ThrowIfNull(file);

        File = file;
        Name = file.Name;
        Size = file.Size;
        ContentType = file.ContentType;
    }

    /// <summary>A stable identity for the queue (a new GUID by default).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>The original file name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The file size in bytes.</summary>
    public long Size { get; set; }

    /// <summary>The browser-reported MIME type.</summary>
    public string ContentType { get; set; } = string.Empty;

    /// <summary>The current upload state.</summary>
    public FileUploadStatus Status { get; set; } = FileUploadStatus.Pending;

    /// <summary>The upload progress in the 0..100 range.</summary>
    public double Progress { get; set; }

    /// <summary>The failure message when <see cref="Status"/> is <see cref="FileUploadStatus.Error"/>.</summary>
    public string? Error { get; set; }

    /// <summary>The browser file; <c>null</c> for metadata-only items.</summary>
    public IBrowserFile? File { get; set; }

    /// <summary>
    /// The maximum number of bytes <see cref="OpenReadStreamAsync"/> may read. The component sets
    /// it to <see cref="FileUpload.MaxFileSize"/> when that parameter is supplied.
    /// </summary>
    public long MaxAllowedSize { get; set; } = long.MaxValue;

    /// <summary>Renders the size in the queue (<c>2.4 MB</c>, …).</summary>
    public string SizeLabel => FormatSize(Size);

    /// <summary>Renders the progress as an integer percentage.</summary>
    public string ProgressLabel =>
        string.Concat(
            Math.Round(Progress, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture),
            "%");

    /// <summary>Opens the browser file's content stream.</summary>
    /// <param name="cancellationToken">Cancels opening the stream.</param>
    /// <returns>The readable stream, bounded by <see cref="MaxAllowedSize"/>.</returns>
    /// <exception cref="InvalidOperationException">The item has no <see cref="File"/>.</exception>
    public Task<Stream> OpenReadStreamAsync(CancellationToken cancellationToken = default)
    {
        if (File is null)
        {
            throw new InvalidOperationException("The upload item has no browser file to read.");
        }

        return Task.FromResult(File.OpenReadStream(MaxAllowedSize, cancellationToken));
    }

    /// <summary>Updates <see cref="Progress"/> and moves the item to <see cref="FileUploadStatus.Uploading"/>.</summary>
    /// <param name="progress">The progress in the 0..100 range; values outside are clamped.</param>
    public void ReportProgress(double progress)
    {
        Progress = Math.Clamp(progress, 0d, 100d);
        Status = FileUploadStatus.Uploading;
        _progressChanged?.Invoke();
    }

    /// <summary>Formats a byte count with a binary unit suffix.</summary>
    /// <param name="bytes">The byte count.</param>
    /// <returns>A compact label such as <c>0 B</c>, <c>512 KB</c> or <c>2.4 MB</c>.</returns>
    public static string FormatSize(long bytes)
    {
        if (bytes <= 0)
        {
            return "0 B";
        }

        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        var index = Math.Min(units.Length - 1, (int)Math.Floor(Math.Log(bytes, 1024)));
        var value = bytes / Math.Pow(1024, index);
        var format = index == 0 ? "0" : "0.#";
        return string.Concat(value.ToString(format, CultureInfo.InvariantCulture), " ", units[index]);
    }

    internal CancellationTokenSource? UploadCts { get; set; }

    internal void AttachProgressListener(Action listener) => _progressChanged = listener;
}

/// <summary>A file that validation refused to queue.</summary>
public sealed class FileUploadRejection
{
    /// <summary>The rejected file name.</summary>
    public required string FileName { get; init; }

    /// <summary>The rejected file size in bytes.</summary>
    public long Size { get; init; }

    /// <summary>The validation rule that rejected it.</summary>
    public required FileUploadRejectionReason Reason { get; init; }

    /// <summary>A human-readable, localized explanation.</summary>
    public required string Message { get; init; }
}
