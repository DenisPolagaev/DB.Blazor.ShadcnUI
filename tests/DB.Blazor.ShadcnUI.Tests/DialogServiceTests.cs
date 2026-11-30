using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the dialog service contract: the typed result of <c>ShowAsync</c>/<c>ConfirmAsync</c>, the
/// options that reach the ResponsiveDialog, simultaneous dialogs and the host's close/remove
/// choreography (including cancelling the waiters on dispose).
/// </summary>
public class DialogServiceTests : BunitContext
{
    private static readonly TimeSpan ResultTimeout = TimeSpan.FromSeconds(5);

    private readonly ShadcnDialogService _dialogs = new();

    public DialogServiceTests()
    {
        // ResponsiveDialog imports its breakpoint module after the first render; the call is not
        // asserted here, so loose mode is enough.
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(_dialogs);
    }

    [Fact]
    public async Task ConfirmAsync_ConfirmButtonReturnsTrue()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync("Delete customer?");

        cut.WaitForElement("[data-slot='dialog-confirm']");
        Assert.Equal("OK", cut.Find("[data-slot='dialog-confirm']").TextContent.Trim());
        Assert.Equal("Cancel", cut.Find("[data-slot='dialog-cancel']").TextContent.Trim());

        await cut.Find("[data-slot='dialog-confirm']").ClickAsync();

        Assert.True(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
    }

    [Fact]
    public async Task ConfirmAsync_CancelButtonReturnsFalse()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync("Delete customer?");

        cut.WaitForElement("[data-slot='dialog-cancel']");
        await cut.Find("[data-slot='dialog-cancel']").ClickAsync();

        Assert.False(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
    }

    [Fact]
    public async Task ConfirmAsync_OverlayClickReturnsFalse()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync("Delete customer?");

        cut.WaitForElement("[data-slot='dialog-overlay']");
        await cut.Find("[data-slot='dialog-overlay']").ClickAsync();

        Assert.False(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConfirmAsync_CloseButtonReturnsFalse()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync("Delete customer?");

        cut.WaitForElement("[data-slot='dialog-close']");
        await cut.Find("[data-slot='dialog-close']").ClickAsync();

        Assert.False(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ConfirmAsync_DestructiveVariantIsAppliedToTheConfirmButton()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ConfirmAsync(
            "Delete customer?",
            "This action cannot be undone.",
            confirmText: "Delete",
            confirmVariant: ButtonVariant.Destructive);

        cut.WaitForElement("[data-slot='dialog-confirm']");
        var confirm = cut.Find("[data-slot='dialog-confirm']");
        Assert.Equal("Delete", confirm.TextContent.Trim());
        Assert.Equal("destructive", confirm.GetAttribute("data-variant"));
        Assert.Contains("destructive", confirm.ClassName);

        await confirm.ClickAsync();
        Assert.True(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_PassesParametersAndReturnsTheTypedResult()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>(
            new Dictionary<string, object?> { ["Name"] = "Ada Lovelace" });

        cut.WaitForElement("[data-slot='test-dialog']");
        var dialog = cut.FindComponent<TestDialog>();
        Assert.Equal("Ada Lovelace", dialog.Instance.Name);
        var handle = dialog.Instance.Dialog;
        Assert.False(handle.IsClosed);

        await cut.InvokeAsync(() =>
        {
            handle.Close("ok");
            return Task.CompletedTask;
        });

        Assert.True(handle.IsClosed);
        Assert.Equal("ok", await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_CancelYieldsNull()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>();

        cut.WaitForElement("[data-slot='test-dialog']");
        var dialog = cut.FindComponent<TestDialog>();

        await cut.InvokeAsync(() =>
        {
            dialog.Instance.Dialog.Cancel();
            return Task.CompletedTask;
        });

        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_CloseThroughOpenChangedYieldsNull()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>();

        cut.WaitForElement("[data-slot='dialog-content']");

        // Closing the component (as Escape/overlay do through the root) reports OpenChanged(false).
        await cut.InvokeAsync(() => cut.FindComponent<ResponsiveDialog>().Instance.CloseAsync());

        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_AppliesTitleDescriptionBreakpointAndClass()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>(options: new DialogOptions
        {
            Title = "Edit customer",
            Description = "Changes are saved instantly.",
            Breakpoint = 640,
            Class = "custom-dialog-panel",
        });

        cut.WaitForElement("[data-slot='dialog-content']");

        var dialog = cut.FindComponent<ResponsiveDialog>();
        Assert.Equal("Edit customer", dialog.Instance.Title);
        Assert.Equal("Changes are saved instantly.", dialog.Instance.Description);
        Assert.Equal(640, dialog.Instance.Breakpoint);
        Assert.Equal("Edit customer", cut.Find("[data-slot='dialog-title']").TextContent.Trim());
        Assert.Equal("Changes are saved instantly.", cut.Find("[data-slot='dialog-description']").TextContent.Trim());
        Assert.Equal("640", cut.Find("[data-slot='responsive-dialog']").GetAttribute("data-breakpoint"));
        Assert.Contains("custom-dialog-panel", cut.Find("[data-slot='dialog-content']").ClassName);

        // Keep the awaiting caller from hanging when the test ends.
        await cut.InvokeAsync(() =>
        {
            cut.FindComponent<TestDialog>().Instance.Dialog.Cancel();
            return Task.CompletedTask;
        });
        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_RendersTwoDialogsAtOnce()
    {
        var cut = Render<DialogHost>();
        var first = _dialogs.ShowAsync<TestDialog, string>(new Dictionary<string, object?> { ["Name"] = "first" });
        var second = _dialogs.ShowAsync<TestDialog, string>(new Dictionary<string, object?> { ["Name"] = "second" });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='dialog-content']").Count));
        Assert.Equal(2, _dialogs.Requests.Count);

        var names = cut.FindComponents<TestDialog>().Select(dialog => dialog.Instance.Name).ToArray();
        Assert.Contains("first", names);
        Assert.Contains("second", names);

        await cut.InvokeAsync(() =>
        {
            foreach (var dialog in cut.FindComponents<TestDialog>())
            {
                dialog.Instance.Dialog.Cancel();
            }

            return Task.CompletedTask;
        });

        Assert.Null(await first.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        Assert.Null(await second.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
    }

    [Fact]
    public async Task DialogHost_ReactsToTheServiceAndRemovesTheSettledRequest()
    {
        var cut = Render<DialogHost>();
        Assert.Empty(cut.FindAll("[data-slot='dialog-content']"));

        var result = _dialogs.ShowAsync<TestDialog, string>();
        cut.WaitForElement("[data-slot='dialog-content']");
        Assert.Single(_dialogs.Requests);

        await cut.InvokeAsync(() =>
        {
            cut.FindComponent<TestDialog>().Instance.Dialog.Close("done");
            return Task.CompletedTask;
        });

        Assert.Equal("done", await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
        cut.WaitForAssertion(() => Assert.Empty(_dialogs.Requests));
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("[data-slot='dialog-content']")));
    }

    [Fact]
    public async Task DialogHost_DisposeCancelsEveryPendingRequest()
    {
        var cut = Render<DialogHost>();
        var result = _dialogs.ShowAsync<TestDialog, string>();

        cut.WaitForElement("[data-slot='dialog-content']");
        Assert.False(result.IsCompleted);

        ((IDisposable)cut.Instance).Dispose();

        Assert.Null(await result.WaitAsync(ResultTimeout, Xunit.TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ShowAsync_RejectsAReservedDialogParameter()
    {
        var parameters = new Dictionary<string, object?>
        {
            ["Dialog"] = new DialogInstance(),
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _dialogs.ShowAsync<TestDialog, string>(parameters));
        Assert.Empty(_dialogs.Requests);
    }

    [Fact]
    public void AddShadcnDialogs_RegistersTheServiceAndItsInterface()
    {
        var services = new ServiceCollection();
        services.AddShadcnDialogs();

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var concrete = scope.ServiceProvider.GetRequiredService<ShadcnDialogService>();
        var contract = scope.ServiceProvider.GetRequiredService<IShadcnDialogService>();
        Assert.Same(concrete, contract);
    }

    /// <summary>A minimal dialog component: it accepts the typed handle and exposes the parameters.</summary>
    public sealed class TestDialog : ComponentBase
    {
        [Parameter] public DialogInstance<string> Dialog { get; set; } = default!;

        [Parameter] public string? Name { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "data-slot", "test-dialog");
            builder.AddContent(2, $"Name: {Name}");
            builder.CloseElement();
        }
    }
}
