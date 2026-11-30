using System.Text;
using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="FileUpload"/> contract: the native InputFile/dropzone markup, per-file
/// validation (count, size, extension), append/replace and single-file modes, the upload status
/// machine, progress notifications, error isolation, retry/remove and the queue rendering.
/// </summary>
public class FileUploadTests : BunitContext
{
    public FileUploadTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void RendersRootDropzoneAndNativeInput()
    {
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.Accept, "image/png")
            .Add(p => p.Class, "max-w-sm"));

        var root = cut.Find("div[data-slot='file-upload']");
        Assert.Contains("cn-file-upload", root.ClassName);
        Assert.Contains("max-w-sm", root.ClassName);

        var dropzone = cut.Find("[data-slot='file-upload-dropzone']");
        Assert.Equal("button", dropzone.GetAttribute("role"));
        Assert.Equal("0", dropzone.GetAttribute("tabindex"));
        Assert.Contains("border-dashed", dropzone.ClassName);

        var input = cut.Find("input[data-slot='file-upload-input']");
        Assert.Equal("file", input.GetAttribute("type"));
        Assert.NotNull(input.GetAttribute("multiple"));
        Assert.Equal("image/png", input.GetAttribute("accept"));
        Assert.Null(input.GetAttribute("disabled"));
        Assert.Empty(cut.FindAll("[data-slot='file-upload-queue']"));
    }

    [Fact]
    public async Task AddFiles_AppendsAndRaisesFilesChanged()
    {
        var changes = new List<IReadOnlyList<FileUploadItem>>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.FilesChanged, files => changes.Add(files)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("a.txt", 10),
            File("b.txt", 20),
        ]));

        Assert.Equal(2, cut.Instance.Items.Count);
        Assert.Equal(new[] { "a.txt", "b.txt" }, cut.Instance.Items.Select(item => item.Name));
        Assert.Equal(FileUploadStatus.Pending, cut.Instance.Items[0].Status);
        Assert.Equal(2, changes[^1].Count);
        Assert.Equal(2, cut.FindAll("[data-slot='file-upload-item']").Count);
    }

    [Fact]
    public async Task AppendFalse_ReplacesTheQueue()
    {
        var cut = Render<FileUpload>(parameters => parameters.Add(p => p.Append, false));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("first.txt", 1)]));
        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("second.txt", 1)]));

        var item = Assert.Single(cut.Instance.Items);
        Assert.Equal("second.txt", item.Name);
    }

    [Fact]
    public async Task SingleMode_KeepsOnlyTheNewestFile()
    {
        var rejections = new List<FileUploadRejection>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.Multiple, false)
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("first.txt", 1)]));
        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("second.txt", 1),
            File("ignored.txt", 1),
        ]));

        var item = Assert.Single(cut.Instance.Items);
        Assert.Equal("second.txt", item.Name);
        var rejection = Assert.Single(rejections);
        Assert.Equal("ignored.txt", rejection.FileName);
        Assert.Equal(FileUploadRejectionReason.TooManyFiles, rejection.Reason);
    }

    [Fact]
    public async Task MaxFileCount_RejectsTheOverflow()
    {
        var rejections = new List<FileUploadRejection>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.MaxFileCount, 2)
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("a.txt", 1),
            File("b.txt", 1),
            File("c.txt", 1),
        ]));

        Assert.Equal(2, cut.Instance.Items.Count);
        var rejection = Assert.Single(rejections);
        Assert.Equal("c.txt", rejection.FileName);
        Assert.Equal(FileUploadRejectionReason.TooManyFiles, rejection.Reason);
        Assert.Contains("at most 2", rejection.Message);
    }

    [Fact]
    public async Task MaxFileSize_RejectsAnOversizedFile()
    {
        var rejections = new List<FileUploadRejection>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.MaxFileSize, 1024L)
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("small.txt", 512),
            File("large.txt", 2048),
        ]));

        Assert.Single(cut.Instance.Items);
        Assert.Equal("small.txt", cut.Instance.Items[0].Name);
        var rejection = Assert.Single(rejections);
        Assert.Equal("large.txt", rejection.FileName);
        Assert.Equal(FileUploadRejectionReason.FileTooLarge, rejection.Reason);
        Assert.Contains("1 KB", rejection.Message);
    }

    [Theory]
    [InlineData(".png", "sample.png", "image/png", true)]
    [InlineData(".pdf", "sample.pdf", "application/pdf", true)]
    [InlineData("image/*", "sample.jpg", "image/jpeg", true)]
    [InlineData(".png", "sample.txt", "text/plain", false)]
    public async Task Accept_ValidatesExtensionsAndMimeTypes(
        string accept,
        string fileName,
        string contentType,
        bool expected)
    {
        var cut = Render<FileUpload>(parameters => parameters.Add(p => p.Accept, accept));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File(fileName, 10, contentType),
        ]));

        Assert.Equal(expected ? 1 : 0, cut.Instance.Items.Count);
    }

    [Fact]
    public async Task AllowedExtensions_RejectsAnUnlistedExtension()
    {
        var rejections = new List<FileUploadRejection>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.AllowedExtensions, new[] { ".png", ".pdf" })
            .Add(p => p.Rejected, rejection => rejections.Add(rejection)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("photo.png", 10),
            File("notes.txt", 10),
        ]));

        Assert.Single(cut.Instance.Items);
        Assert.Equal("photo.png", cut.Instance.Items[0].Name);
        Assert.Equal(FileUploadRejectionReason.ExtensionNotAllowed, Assert.Single(rejections).Reason);
    }

    [Fact]
    public async Task UploadHandler_TransitionsToCompleteAndRaisesFileCompleted()
    {
        var completed = new List<FileUploadItem>();
        var progress = new List<double>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.UploadHandler, (item, _) =>
            {
                item.ReportProgress(40);
                progress.Add(item.Progress);
                item.ReportProgress(100);
                return Task.CompletedTask;
            })
            .Add(p => p.FileCompleted, item => completed.Add(item)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("report.pdf", 64)]));

        var item = Assert.Single(cut.Instance.Items);
        Assert.Equal(FileUploadStatus.Complete, item.Status);
        Assert.Equal(100, item.Progress);
        Assert.Null(item.Error);
        Assert.Same(item, Assert.Single(completed));
        Assert.Contains(40, progress);
    }

    [Fact]
    public async Task UploadHandlerFailure_IsIsolatedToThatFile()
    {
        var failed = new List<FileUploadItem>();
        var completed = new List<FileUploadItem>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.UploadHandler, (item, _) => item.Name == "bad.txt"
                ? throw new InvalidOperationException("storage offline")
                : Task.CompletedTask)
            .Add(p => p.FileFailed, item => failed.Add(item))
            .Add(p => p.FileCompleted, item => completed.Add(item)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("bad.txt", 1),
            File("good.txt", 1),
        ]));

        Assert.Equal(FileUploadStatus.Error, cut.Instance.Items[0].Status);
        Assert.Equal("storage offline", cut.Instance.Items[0].Error);
        Assert.Equal(FileUploadStatus.Complete, cut.Instance.Items[1].Status);
        Assert.Single(failed);
        Assert.Single(completed);
    }

    [Fact]
    public async Task Retry_RunsAFailedFileAgain()
    {
        var attempts = 0;
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.UploadHandler, (_, _) =>
            {
                attempts++;
                return attempts == 1
                    ? Task.FromException(new InvalidOperationException("temporary"))
                    : Task.CompletedTask;
            }));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("retry.txt", 1)]));
        Assert.Equal(FileUploadStatus.Error, cut.Instance.Items[0].Status);

        await cut.InvokeAsync(() => cut.Instance.RetryAsync(cut.Instance.Items[0]));

        Assert.Equal(2, attempts);
        Assert.Equal(FileUploadStatus.Complete, cut.Instance.Items[0].Status);
        Assert.Null(cut.Instance.Items[0].Error);
    }

    [Fact]
    public async Task RemoveFile_DropsTheItemAndReportsTheSnapshot()
    {
        var changes = new List<IReadOnlyList<FileUploadItem>>();
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.FilesChanged, files => changes.Add(files)));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync(
        [
            File("a.txt", 1),
            File("b.txt", 1),
        ]));

        var removed = cut.Instance.Items[0];
        await cut.InvokeAsync(() => cut.Instance.RemoveAsync(removed));

        Assert.Single(cut.Instance.Items);
        Assert.DoesNotContain(removed, cut.Instance.Items);
        Assert.Single(changes[^1]);
        Assert.Equal("b.txt", changes[^1][0].Name);
        Assert.DoesNotContain("a.txt", cut.Find("[data-slot='file-upload-queue']").TextContent);
    }

    [Fact]
    public async Task Disabled_RejectsInputAndDoesNotOpenThePicker()
    {
        var cut = Render<FileUpload>(parameters => parameters.Add(p => p.Disabled, true));

        await cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("a.txt", 1)]));
        cut.Find("[data-slot='file-upload-dropzone']").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.Empty(cut.Instance.Items);
        Assert.NotNull(cut.Find("input[data-slot='file-upload-input']").GetAttribute("disabled"));
        Assert.Equal("-1", cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("tabindex"));
        Assert.Empty(JSInterop.Invocations["eval"]);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void KeyboardActivation_OpensTheNativePicker(string key)
    {
        var cut = Render<FileUpload>();

        cut.Find("[data-slot='file-upload-dropzone']").KeyDown(new KeyboardEventArgs { Key = key });

        var invocation = Assert.Single(JSInterop.Invocations["eval"]);
        Assert.Contains("click()", invocation.Arguments[0]?.ToString());
    }

    [Fact]
    public void ClickingTheDropzone_OpensTheNativePicker()
    {
        var cut = Render<FileUpload>();

        cut.Find("[data-slot='file-upload-dropzone']").Click();

        Assert.Single(JSInterop.Invocations["eval"]);
    }

    [Fact]
    public async Task Dropzone_DragEventsToggleTheDraggingAttribute()
    {
        var cut = Render<FileUpload>();
        var dropzone = cut.Find("[data-slot='file-upload-dropzone']");
        Assert.Null(dropzone.GetAttribute("data-dragging"));

        await dropzone.TriggerEventAsync("ondragenter", new DragEventArgs());
        Assert.Equal("true", cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("data-dragging"));

        await cut.Find("[data-slot='file-upload-dropzone']").TriggerEventAsync("ondragleave", new DragEventArgs());
        Assert.Null(cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("data-dragging"));

        await cut.Find("[data-slot='file-upload-dropzone']").TriggerEventAsync("ondragover", new DragEventArgs());
        Assert.Equal("true", cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("data-dragging"));

        await cut.Find("[data-slot='file-upload-dropzone']").TriggerEventAsync("ondrop", new DragEventArgs());
        Assert.Null(cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("data-dragging"));
    }

    [Fact]
    public async Task Progress_RendersTheQueueProgressSlotWhileUploading()
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = Render<FileUpload>(parameters => parameters
            .Add(p => p.UploadHandler, async (item, _) =>
            {
                item.ReportProgress(42);
                started.SetResult();
                await release.Task;
            }));

        var upload = cut.InvokeAsync(() => cut.Instance.AddFilesAsync([File("slow.txt", 1)]));
        await started.Task;

        cut.WaitForAssertion(() =>
        {
            var item = cut.Find("[data-slot='file-upload-item']");
            Assert.Equal("uploading", item.GetAttribute("data-status"));
            Assert.NotNull(cut.Find("[data-slot='file-upload-progress']"));
            Assert.Equal("42", cut.Find("[data-slot='progress']").GetAttribute("aria-valuenow"));
        });

        release.SetResult();
        await upload;

        Assert.Equal("complete", cut.Find("[data-slot='file-upload-item']").GetAttribute("data-status"));
        Assert.Empty(cut.FindAll("[data-slot='file-upload-progress']"));
    }

    [Fact]
    public async Task FilesParameter_RendersASeededQueue()
    {
        var seed = new FileUploadItem
        {
            Name = "seeded.pdf",
            Size = 2048,
            ContentType = "application/pdf",
        };

        var cut = Render<FileUpload>(parameters => parameters.Add(p => p.Files, new[] { seed }));

        Assert.Same(seed, Assert.Single(cut.Instance.Items));
        var item = cut.Find("[data-slot='file-upload-item']");
        Assert.Contains("seeded.pdf", item.TextContent);
        Assert.Contains("2 KB", item.TextContent);
    }

    [Fact]
    public async Task OpenReadStreamAsync_ReturnsTheBrowserContent()
    {
        var item = new FileUploadItem(File("hello.txt", 5, content: "hello"));

        await using var stream = await item.OpenReadStreamAsync(Xunit.TestContext.Current.CancellationToken);
        using var reader = new StreamReader(stream);

        Assert.Equal("hello", await reader.ReadToEndAsync(Xunit.TestContext.Current.CancellationToken));
    }

    private static FakeBrowserFile File(
        string name,
        long size,
        string contentType = "text/plain",
        string content = "data") => new(name, size, contentType, content);

    /// <summary>A minimal <see cref="IBrowserFile"/> for validation and upload tests.</summary>
    private sealed class FakeBrowserFile : IBrowserFile
    {
        private readonly byte[] _content;

        public FakeBrowserFile(string name, long size, string contentType, string content)
        {
            Name = name;
            Size = size;
            ContentType = contentType;
            _content = Encoding.UTF8.GetBytes(content);
        }

        public string Name { get; }

        public DateTimeOffset LastModified { get; } = DateTimeOffset.UtcNow;

        public long Size { get; }

        public string ContentType { get; }

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default)
        {
            if (Size > maxAllowedSize)
            {
                throw new IOException("The file exceeds the maximum allowed size.");
            }

            return new MemoryStream(_content, writable: false);
        }
    }
}
