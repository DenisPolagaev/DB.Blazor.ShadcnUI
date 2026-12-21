using System.Globalization;
using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// A shadcn-styled file upload: a dropzone, a hidden <see cref="InputFile"/>, a queue with one row
/// per file, per-file validation and optional upload execution.
/// </summary>
/// <remarks>
/// <para>
/// The component owns the queue unless <see cref="Files"/> is supplied. Picking files is native:
/// the <see cref="InputFile"/> is stretched invisibly over the dropzone, so a mouse click and the
/// Enter/Space key both open the browser picker, and a browser file drop reaches the input without
/// a JavaScript dependency. <see cref="OpenFilePickerAsync"/> exposes the same action for a custom
/// trigger.
/// </para>
/// <para>
/// Validation runs before a file enters the queue (count, size, extension/MIME). Rejections are
/// reported through <see cref="Rejected"/>; valid files become <see cref="FileUploadItem"/> rows.
/// When <see cref="UploadHandler"/> is set the component invokes it once per file, in order, with a
/// cancellation token; a failure marks only that row and never cancels the remaining uploads. When
/// no handler is set the rows stay <see cref="FileUploadStatus.Pending"/> so the consumer can upload
/// them later through <see cref="UploadAsync"/> or <see cref="RetryAsync"/>.
/// </para>
/// </remarks>
public partial class FileUpload : ShadcnFieldBase, IDisposable
{
    private readonly List<FileUploadItem> _items = [];
    private readonly string _inputId = ShadcnId.New("file-upload-input");
    private IReadOnlyList<FileUploadItem>? _syncedFiles;
    private bool _isDragging;
    private bool _disposed;

    /// <summary>JS is used only to programmatically click the native file input.</summary>
    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The ambient form context, used to notify <c>EditForm</c> when the queue changes.</summary>
    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>Allows picking more than one file, <c>true</c> by default.</summary>
    [Parameter]
    public bool Multiple { get; set; } = true;

    /// <summary>Adds picks to the existing queue; <c>false</c> replaces it. Single-file mode always replaces.</summary>
    [Parameter]
    public bool Append { get; set; } = true;

    /// <summary>The maximum number of files in the queue; unlimited by default.</summary>
    [Parameter]
    public int? MaxFileCount { get; set; }

    /// <summary>The maximum size of one file in bytes; unlimited by default.</summary>
    [Parameter]
    public long? MaxFileSize { get; set; }

    /// <summary>A comma-separated list of extensions and/or MIME types for the native picker and validation.</summary>
    [Parameter]
    public string? Accept { get; set; }

    /// <summary>An explicit extension allow-list checked case-insensitively (for example <c>.png</c>).</summary>
    [Parameter]
    public IReadOnlyList<string>? AllowedExtensions { get; set; }

    /// <summary>Renders the dropzone; <c>true</c> by default.</summary>
    [Parameter]
    public bool ShowDropzone { get; set; } = true;

    /// <summary>The main dropzone label; <c>Drop files here</c> by default.</summary>
    [Parameter]
    public string? DropzoneText { get; set; }

    /// <summary>The secondary dropzone label; <c>Choose file</c> by default.</summary>
    [Parameter]
    public string? ChooseText { get; set; }

    /// <summary>
    /// Per-file upload callback. Receives the item and a token cancelled by removal or disposal;
    /// the row is marked <see cref="FileUploadStatus.Uploading"/> before the call and
    /// <see cref="FileUploadStatus.Complete"/> after it returns. The handler can call
    /// <see cref="FileUploadItem.ReportProgress"/> or read the stream through
    /// <see cref="FileUploadItem.OpenReadStreamAsync"/>.
    /// </summary>
    [Parameter]
    public Func<FileUploadItem, CancellationToken, Task>? UploadHandler { get; set; }

    /// <summary>Fires for every picked file that validation refused.</summary>
    [Parameter]
    public EventCallback<FileUploadRejection> Rejected { get; set; }

    /// <summary>The controlled queue. When supplied, the component renders it and reports edits back.</summary>
    [Parameter]
    public IReadOnlyList<FileUploadItem>? Files { get; set; }

    /// <summary>Fires with a snapshot whenever the queue is replaced, extended or reduced.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<FileUploadItem>> FilesChanged { get; set; }

    /// <summary>Fires after a handler completes one file successfully.</summary>
    [Parameter]
    public EventCallback<FileUploadItem> FileCompleted { get; set; }

    /// <summary>Fires after a handler fails one file.</summary>
    [Parameter]
    public EventCallback<FileUploadItem> FileFailed { get; set; }

    /// <summary>An expression for <c>EditForm</c> validation; the field is notified when the queue changes.</summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<FileUploadItem>?>>? ValueExpression { get; set; }

    /// <summary>The current queue, including items supplied through <see cref="Files"/>.</summary>
    public IReadOnlyList<FileUploadItem> Items => _items;

    /// <summary>The localized main dropzone label.</summary>
    private string DropzoneLabel => DropzoneText ?? ShadcnLocalizer.Get("DropFilesHere");

    /// <summary>The localized secondary dropzone label.</summary>
    private string ChooseLabel => ChooseText ?? ShadcnLocalizer.Get("ChooseFile");

    private string EffectiveAriaLabel => AriaLabel ?? ShadcnLocalizer.Get("DropFilesHere");

    /// <summary>Maps the upload lifecycle onto the <see cref="Attachment"/> part state.</summary>
    private static AttachmentState AttachmentStateFor(FileUploadItem item) => item.Status switch
    {
        FileUploadStatus.Uploading => AttachmentState.Uploading,
        FileUploadStatus.Error => AttachmentState.Error,
        FileUploadStatus.Complete => AttachmentState.Done,
        _ => AttachmentState.Idle,
    };

    private string? Classes => MergeClass("cn-file-upload flex w-full flex-col gap-3");

    /// <summary>
    /// The dropzone id: the enclosing <c>Field</c>'s control id, which its label targets. A standalone
    /// dropzone keeps no id, and an explicit <c>Id</c> stays on the native input (the element the
    /// component's <c>Id</c> has always identified), so the two never share an id.
    /// </summary>
    private string? DropzoneId => Field?.ControlId;

    /// <summary>
    /// The native input id: an explicit <c>Id</c> wins, then the field's <c>-input</c> sibling of the
    /// dropzone id; standalone use keeps the generated id.
    /// </summary>
    private string EffectiveInputId => Id
        ?? (Field?.ControlId is { } fieldId ? string.Concat(fieldId, "-input") : _inputId);

    /// <summary>Splatted root attributes with the explicit <c>Class</c>/<c>Style</c> winning.</summary>
    private IReadOnlyDictionary<string, object>? RootAttributes => FormAttributeSplat.Root(AdditionalAttributes);

    private string? DropzoneClasses => MergeClass(Cx(
        "cn-file-upload-dropzone relative flex min-h-32 cursor-pointer flex-col items-center justify-center gap-2 overflow-hidden rounded-lg border border-dashed border-input bg-background p-6 text-center transition-colors hover:bg-muted/50",
        _isDragging ? "border-primary bg-primary/5" : null,
        Disabled ? "cursor-not-allowed opacity-50" : null));

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (Files is not null && !ReferenceEquals(Files, _syncedFiles))
        {
            _syncedFiles = Files;
            _items.Clear();
            foreach (var item in Files)
            {
                PrepareItem(item);
                _items.Add(item);
            }
        }
    }

    /// <summary>Opens the native file picker (the same action as clicking the dropzone).</summary>
    /// <returns>A task that completes when the interop call is issued.</returns>
    public async Task OpenFilePickerAsync()
    {
        if (Disabled || _disposed)
        {
            return;
        }

        try
        {
            // InputFile exposes only its ElementReference; Blazor has no click API for it, so the
            // browser's native click is issued by id. This is the only interop call in the component.
            var elementId = System.Text.Json.JsonSerializer.Serialize(EffectiveInputId);
            await Js.InvokeVoidAsync(
                "eval",
                $"document.getElementById({elementId})?.click()");
        }
        catch (Exception exception) when (exception is JSException or JSDisconnectedException or InvalidOperationException or ObjectDisposedException)
        {
            // A prerendered page or a disconnected circuit cannot open a picker; the next click
            // after hydration works.
        }
    }

    /// <summary>Adds browser files to the queue after validation.</summary>
    /// <param name="files">The files to validate and queue.</param>
    /// <returns>A task that completes after validation and any configured uploads.</returns>
    public async Task AddFilesAsync(IEnumerable<IBrowserFile> files)
    {
        ArgumentNullException.ThrowIfNull(files);

        if (Disabled || _disposed)
        {
            return;
        }

        var incoming = files.ToList();
        if (incoming.Count == 0)
        {
            return;
        }

        var replace = !Multiple || !Append;
        var maxCount = Multiple
            ? MaxFileCount ?? int.MaxValue
            : Math.Min(MaxFileCount ?? 1, 1);
        var count = replace ? 0 : _items.Count;

        var accepted = new List<FileUploadItem>(incoming.Count);
        var rejected = new List<FileUploadRejection>();

        for (var index = 0; index < incoming.Count; index++)
        {
            var file = incoming[index];

            if (!Multiple && index > 0)
            {
                rejected.Add(Reject(file, FileUploadRejectionReason.TooManyFiles, LocalizedTooManyFiles(maxCount)));
                continue;
            }

            if (count >= maxCount)
            {
                rejected.Add(Reject(file, FileUploadRejectionReason.TooManyFiles, LocalizedTooManyFiles(maxCount)));
                continue;
            }

            if (MaxFileSize is long maxSize && file.Size > maxSize)
            {
                rejected.Add(Reject(
                    file,
                    FileUploadRejectionReason.FileTooLarge,
                    ShadcnLocalizer.Format(
                        "File \"{0}\" exceeds the maximum size of {1}.",
                        file.Name,
                        FileUploadItem.FormatSize(maxSize))));
                continue;
            }

            if (!IsAccepted(file))
            {
                rejected.Add(Reject(
                    file,
                    FileUploadRejectionReason.ExtensionNotAllowed,
                    ShadcnLocalizer.Format("File \"{0}\" is not an accepted file type.", file.Name)));
                continue;
            }

            var item = new FileUploadItem(file)
            {
                MaxAllowedSize = MaxFileSize ?? long.MaxValue,
            };

            PrepareItem(item);
            accepted.Add(item);
            count++;
        }

        foreach (var rejection in rejected)
        {
            await Rejected.InvokeAsync(rejection);
        }

        if (accepted.Count == 0)
        {
            return;
        }

        if (replace)
        {
            _items.Clear();
        }

        _items.AddRange(accepted);
        await NotifyFilesChangedAsync();
        await NotifyFieldChangedAsync();
        await InvokeAsync(StateHasChanged);

        if (UploadHandler is not null)
        {
            foreach (var item in accepted)
            {
                await UploadAsync(item);
            }
        }
    }

    /// <summary>Uploads one item with <see cref="UploadHandler"/> and updates its status.</summary>
    /// <param name="item">The item to upload.</param>
    /// <param name="cancellationToken">Cancels this upload.</param>
    /// <returns>A task that completes when the handler finishes or fails.</returns>
    public async Task UploadAsync(FileUploadItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (UploadHandler is null || Disabled || _disposed)
        {
            return;
        }

        item.UploadCts?.Cancel();
        item.UploadCts?.Dispose();

        var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        item.UploadCts = cts;
        item.Status = FileUploadStatus.Uploading;
        item.Progress = 0;
        item.Error = null;
        await InvokeAsync(StateHasChanged);

        try
        {
            await UploadHandler(item, cts.Token);

            if (cts.IsCancellationRequested)
            {
                item.Status = FileUploadStatus.Pending;
                item.Progress = 0;
                return;
            }

            if (item.Status == FileUploadStatus.Error)
            {
                item.Error ??= ShadcnLocalizer.Get("Upload failed");
                await FileFailed.InvokeAsync(item);
            }
            else
            {
                item.Status = FileUploadStatus.Complete;
                item.Progress = 100;
                await FileCompleted.InvokeAsync(item);
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            item.Status = FileUploadStatus.Pending;
            item.Progress = 0;
            item.Error = null;
        }
        catch (Exception exception)
        {
            item.Status = FileUploadStatus.Error;
            item.Error = string.IsNullOrWhiteSpace(exception.Message)
                ? ShadcnLocalizer.Get("Upload failed")
                : exception.Message;
            await FileFailed.InvokeAsync(item);
        }
        finally
        {
            if (ReferenceEquals(item.UploadCts, cts))
            {
                item.UploadCts = null;
                cts.Dispose();
            }

            if (!_disposed)
            {
                await InvokeAsync(StateHasChanged);
            }
        }
    }

    /// <summary>Retries a failed item with <see cref="UploadHandler"/>.</summary>
    /// <param name="item">The failed item.</param>
    /// <param name="cancellationToken">Cancels the retry.</param>
    /// <returns>A task that completes when the retry finishes.</returns>
    public async Task RetryAsync(FileUploadItem item, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (UploadHandler is null)
        {
            item.Status = FileUploadStatus.Pending;
            item.Progress = 0;
            item.Error = null;
            return;
        }

        if (item.Status == FileUploadStatus.Error)
        {
            item.Error = null;
        }

        await UploadAsync(item, cancellationToken);
    }

    /// <summary>Removes one item (and cancels its in-flight upload).</summary>
    /// <param name="item">The item to remove.</param>
    /// <returns>A task that completes when the queue snapshot has been reported.</returns>
    public async Task RemoveAsync(FileUploadItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!_items.Remove(item))
        {
            return;
        }

        item.UploadCts?.Cancel();
        item.UploadCts?.Dispose();
        item.UploadCts = null;

        await NotifyFilesChangedAsync();
        await NotifyFieldChangedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <summary>Removes every item from the queue.</summary>
    /// <returns>A task that completes when the empty snapshot has been reported.</returns>
    public async Task ClearAsync()
    {
        if (_items.Count == 0)
        {
            return;
        }

        foreach (var item in _items)
        {
            item.UploadCts?.Cancel();
            item.UploadCts?.Dispose();
            item.UploadCts = null;
        }

        _items.Clear();
        await NotifyFilesChangedAsync();
        await NotifyFieldChangedAsync();
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var item in _items)
        {
            item.UploadCts?.Cancel();
            item.UploadCts?.Dispose();
            item.UploadCts = null;
        }
    }

    private async Task HandleInputFileChangeAsync(InputFileChangeEventArgs args)
    {
        if (Disabled || args.FileCount == 0)
        {
            return;
        }

        IReadOnlyList<IBrowserFile> files;
        try
        {
            // Read every selected file so the component itself can reject the overflow instead of
            // letting InputFile throw before the consumer sees a per-file rejection.
            files = args.GetMultipleFiles(int.MaxValue);
        }
        catch (Exception exception) when (exception is InvalidOperationException or ArgumentException)
        {
            return;
        }

        await AddFilesAsync(files);
    }

    private async Task HandleDropzoneClickAsync(MouseEventArgs args)
    {
        await OpenFilePickerAsync();
    }

    private async Task HandleDropzoneKeyDownAsync(KeyboardEventArgs args)
    {
        if (args.Key is "Enter" or " " or "Spacebar" or "NumpadEnter")
        {
            await OpenFilePickerAsync();
        }
    }

    private void HandleDragEnter(DragEventArgs args)
    {
        if (!Disabled)
        {
            _isDragging = true;
        }
    }

    private void HandleDragOver(DragEventArgs args)
    {
        if (!Disabled)
        {
            _isDragging = true;
        }
    }

    private void HandleDragLeave(DragEventArgs args)
    {
        _isDragging = false;
    }

    private void HandleDrop(DragEventArgs args)
    {
        // The transparent InputFile covers the dropzone, so the browser delivers dropped files to
        // the native input and raises OnChange. This handler only clears the drag affordance.
        _isDragging = false;
    }

    private void PrepareItem(FileUploadItem item)
    {
        item.MaxAllowedSize = MaxFileSize ?? long.MaxValue;
        item.AttachProgressListener(HandleItemProgressChanged);
    }

    private void HandleItemProgressChanged()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            _ = InvokeAsync(StateHasChanged);
        }
        catch (Exception exception) when (exception is ObjectDisposedException or InvalidOperationException)
        {
            // The component was disposed between the handler call and the dispatch.
        }
    }

    private bool IsAccepted(IBrowserFile file)
    {
        var hasExtensions = AllowedExtensions is { Count: > 0 };
        var accept = Accept?.Trim();
        var hasAccept = !string.IsNullOrWhiteSpace(accept) && accept != "*";

        if (!hasExtensions && !hasAccept)
        {
            return true;
        }

        var extension = NormalizeExtension(Path.GetExtension(file.Name));

        if (hasExtensions &&
            AllowedExtensions!.Any(candidate =>
                string.Equals(NormalizeExtension(candidate), extension, StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        if (!hasAccept)
        {
            return false;
        }

        var contentType = file.ContentType.Split(';', 2)[0].Trim();
        foreach (var token in accept!.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token == "*")
            {
                return true;
            }

            if (token.Length > 0 && token[0] == '.' &&
                string.Equals(token, extension, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (token.Contains('/', StringComparison.Ordinal))
            {
                if (token.EndsWith("/*", StringComparison.Ordinal))
                {
                    var prefix = token[..^1];
                    if (contentType.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }
                }
                else if (string.Equals(token, contentType, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                continue;
            }

            // A bare token ("pdf") is treated as an extension.
            if (string.Equals(NormalizeExtension(token), extension, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            return string.Empty;
        }

        return extension.Length > 0 && extension[0] == '.' ? extension : string.Concat(".", extension);
    }

    private static FileUploadRejection Reject(
        IBrowserFile file,
        FileUploadRejectionReason reason,
        string message) => new()
        {
            FileName = file.Name,
            Size = file.Size,
            Reason = reason,
            Message = message,
        };

    private static string LocalizedTooManyFiles(int maxCount) =>
        ShadcnLocalizer.Format(
            "You can upload at most {0} file(s).",
            maxCount.ToString(CultureInfo.InvariantCulture));

    private Task NotifyFilesChangedAsync() =>
        FilesChanged.HasDelegate
            ? FilesChanged.InvokeAsync(Snapshot())
            : Task.CompletedTask;

    private Task NotifyFieldChangedAsync()
    {
        if (CurrentEditContext is not null && ValueExpression is not null)
        {
            CurrentEditContext.NotifyFieldChanged(FieldIdentifier.Create(ValueExpression));
        }

        return Task.CompletedTask;
    }

    private IReadOnlyList<FileUploadItem> Snapshot() => _items.ToArray();


    private static string StatusName(FileUploadStatus status) => status switch
    {
        FileUploadStatus.Uploading => "uploading",
        FileUploadStatus.Complete => "complete",
        FileUploadStatus.Error => "error",
        FileUploadStatus.Rejected => "rejected",
        _ => "pending",
    };

    private static string StatusLabel(FileUploadItem item) => item.Status switch
    {
        FileUploadStatus.Uploading => ShadcnLocalizer.Format("Uploading: {0}% complete", item.ProgressLabel),
        FileUploadStatus.Complete => ShadcnLocalizer.Get("Upload complete"),
        FileUploadStatus.Error => ShadcnLocalizer.Format("Upload failed: {0}", item.Error),
        FileUploadStatus.Rejected => ShadcnLocalizer.Get("Rejected"),
        _ => ShadcnLocalizer.Get("Ready to upload"),
    };

}
