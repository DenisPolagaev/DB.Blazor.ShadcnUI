using DB.Blazor.ShadcnUI.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The <see cref="ToastService.Promise{T}"/> contract: one loading toast while the task runs, then
/// exactly one settled toast (success or error), the outcome overriding the caller's type, and the
/// original exception rethrown after the error toast is queued.
/// </summary>
public class ToastPromiseTests
{
    private readonly ToastService _toasts = new();

    [Fact]
    public async Task Promise_ShowsALoadingToastThenSettlesIntoSuccess()
    {
        var gate = new TaskCompletionSource<int>();

        var task = _toasts.Promise(() => gate.Task, "Saving…", count => $"Saved {count} changes");

        var loading = Assert.Single(_toasts.Toasts);
        Assert.Equal("Saving…", loading.Title);
        Assert.Equal(ToastType.Loading, loading.Type);
        Assert.False(loading.Dismissible);
        Assert.False(loading.CloseButton);

        gate.SetResult(3);

        Assert.Equal(3, await task);
        var success = Assert.Single(_toasts.Toasts);
        Assert.Equal("Saved 3 changes", success.Title);
        Assert.Equal(ToastType.Success, success.Type);
    }

    [Fact]
    public async Task Promise_FailureQueuesAnErrorToastAndRethrows()
    {
        var task = _toasts.Promise<int>(
            () => Task.FromException<int>(new InvalidOperationException("boom")),
            "Saving…",
            count => $"Saved {count} changes");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => task);

        Assert.Equal("boom", exception.Message);
        var toast = Assert.Single(_toasts.Toasts);
        Assert.Equal("boom", toast.Title);
        Assert.Equal(ToastType.Error, toast.Type);
    }

    [Fact]
    public async Task Promise_CustomErrorTitleAndOptionsReachTheSettledToast()
    {
        var task = _toasts.Promise<int>(
            () => Task.FromException<int>(new InvalidOperationException("boom")),
            "Saving…",
            count => $"Saved {count} changes",
            _ => "Could not save",
            new ToastOptions { Description = "Check the log.", Payload = "order-42" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => task);

        var toast = Assert.Single(_toasts.Toasts);
        Assert.Equal("Could not save", toast.Title);
        Assert.Equal("Check the log.", toast.Description);
        Assert.Equal("order-42", toast.Payload);
        Assert.Equal(ToastType.Error, toast.Type);
    }

    [Fact]
    public async Task Promise_NonGenericOverloadUsesTheFixedSuccessTitle()
    {
        var ran = false;

        await _toasts.Promise(
            () =>
            {
                ran = true;
                return Task.CompletedTask;
            },
            "Working…",
            "Done");

        Assert.True(ran);
        var toast = Assert.Single(_toasts.Toasts);
        Assert.Equal("Done", toast.Title);
        Assert.Equal(ToastType.Success, toast.Type);
    }

    [Fact]
    public async Task Promise_RejectsAMissingActionOrTitle()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            _toasts.Promise<int>(null!, "Saving…", count => $"Saved {count} changes"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _toasts.Promise(() => Task.FromResult(1), " ", count => $"Saved {count} changes"));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            _toasts.Promise(() => Task.CompletedTask, "Working…", " "));
    }
}
