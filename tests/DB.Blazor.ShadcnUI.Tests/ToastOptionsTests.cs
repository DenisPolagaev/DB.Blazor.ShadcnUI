using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The F12 toast contract: per-toast options and durations, lifecycle callbacks, pause-on-hover,
/// the accessible markup and the disposal of the per-toast timers.
/// </summary>
public class ToastOptionsTests : BunitContext
{
    public ToastOptionsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ToastService>();
    }

    private ToastService Service => Services.GetRequiredService<ToastService>();

    [Fact]
    public void Show_WithOptions_CopiesEveryOptionIntoTheToast()
    {
        Func<ToastMessage, Task> onClick = _ => Task.CompletedTask;
        Func<ToastMessage, Task> action = _ => Task.CompletedTask;
        var dismissed = 0;
        RenderFragment icon = builder => builder.AddMarkupContent(0, "<svg data-test='custom'></svg>");

        var id = Service.Show("Saved", new ToastOptions
        {
            Description = "Your changes were saved.",
            Type = ToastType.Success,
            Duration = TimeSpan.FromSeconds(3),
            ActionLabel = "Undo",
            Action = action,
            OnClick = onClick,
            OnDismiss = _ => dismissed++,
            Payload = "order-42",
            Dismissible = false,
            CloseButton = false,
            Icon = icon,
        });

        var toast = Assert.Single(Service.Toasts);
        Assert.Equal(id, toast.Id);
        Assert.Equal("Saved", toast.Title);
        Assert.Equal("Your changes were saved.", toast.Description);
        Assert.Equal(ToastType.Success, toast.Type);
        Assert.Equal(TimeSpan.FromSeconds(3), toast.Duration);
        Assert.Equal("Undo", toast.ActionLabel);
        Assert.Same(action, toast.Action);
        Assert.Same(onClick, toast.OnClick);
        Assert.NotNull(toast.OnDismiss);
        Assert.Equal("order-42", toast.Payload);
        Assert.False(toast.Dismissible);
        Assert.False(toast.CloseButton);
        Assert.Same(icon, toast.Icon);

        Service.Dismiss(id);
        Assert.Equal(1, dismissed);
    }

    [Fact]
    public void Show_LegacySignature_StillMapsDescriptionActionAndType()
    {
        Service.Show("Saved", "Your changes were saved.", "Undo", ToastType.Warning);

        var toast = Assert.Single(Service.Toasts);
        Assert.Equal("Your changes were saved.", toast.Description);
        Assert.Equal("Undo", toast.ActionLabel);
        Assert.Equal(ToastType.Warning, toast.Type);
        Assert.Null(toast.Action);
        Assert.Null(toast.Duration);
    }

    [Fact]
    public void Show_TitleOnly_QueuesAPlainDismissibleToast()
    {
        Service.Show("Saved");

        var toast = Assert.Single(Service.Toasts);
        Assert.Equal(ToastType.Default, toast.Type);
        Assert.True(toast.Dismissible);
        Assert.True(toast.CloseButton);
        Assert.Null(toast.Description);
        Assert.Null(toast.ActionLabel);
        Assert.Null(toast.Duration);
    }

    [Fact]
    public void Show_TypedHelpersSetTheVariant()
    {
        Service.Success("s");
        Service.Info("i");
        Service.Warning("w");
        Service.Error("e");
        Service.Loading("l");

        Assert.Equal(
            [ToastType.Loading, ToastType.Error, ToastType.Warning, ToastType.Info, ToastType.Success],
            Service.Toasts.Select(toast => toast.Type));
    }

    [Fact]
    public void Dismiss_InvokesOnDismissExactlyOnce()
    {
        var dismissed = 0;
        var id = Service.Show("Saved", new ToastOptions { OnDismiss = _ => dismissed++ });

        Assert.True(Service.Dismiss(id));
        Assert.False(Service.Dismiss(id));
        Assert.Equal(1, dismissed);
        Assert.Empty(Service.Toasts);
    }

    [Fact]
    public void DismissAll_InvokesEveryCallbackAndClearsTheQueue()
    {
        var dismissed = 0;
        Service.Show("First", new ToastOptions { OnDismiss = _ => dismissed++ });
        Service.Show("Second", new ToastOptions { OnDismiss = _ => dismissed++ });

        Assert.Equal(2, Service.DismissAll());
        Assert.Equal(2, dismissed);
        Assert.Empty(Service.Toasts);
        Assert.Equal(0, Service.DismissAll());
    }

    [Fact]
    public void Update_ReplacesPresentationButKeepsIdentity()
    {
        var id = Service.Show("Saved", new ToastOptions
        {
            Description = "Old",
            Type = ToastType.Info,
            Duration = TimeSpan.FromSeconds(5),
        });
        var before = Assert.Single(Service.Toasts);

        var changed = 0;
        Service.Changed += () => changed++;
        Assert.True(Service.Update(id, new ToastOptions
        {
            Description = "New",
            Type = ToastType.Error,
            ActionLabel = "Retry",
            Payload = 7,
            Duration = TimeSpan.FromSeconds(2),
        }));

        var after = Assert.Single(Service.Toasts);
        Assert.Equal(before.Id, after.Id);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
        Assert.Equal("New", after.Description);
        Assert.Equal(ToastType.Error, after.Type);
        Assert.Equal("Retry", after.ActionLabel);
        Assert.Equal(7, after.Payload);
        Assert.Equal(TimeSpan.FromSeconds(2), after.Duration);
        Assert.Equal(1, changed);

        Assert.False(Service.Update(Guid.NewGuid(), new ToastOptions()));
        Assert.Equal(1, changed);
    }

    [Fact]
    public void Toaster_AssignsAlertToErrorAndWarningAndStatusToTheRest()
    {
        var cut = Render<Toaster>();
        Service.Show("Oops", ToastType.Error);
        Service.Show("Careful", ToastType.Warning);
        Service.Show("Saved", ToastType.Success);

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-slot='sonner-toast']").Count));

        foreach (var type in new[] { "error", "warning" })
        {
            var toast = cut.FindAll("[data-slot='sonner-toast']").Single(item => item.GetAttribute("data-type") == type);
            Assert.Equal("alert", toast.GetAttribute("role"));
            Assert.Equal("assertive", toast.GetAttribute("aria-live"));
            Assert.Equal("true", toast.GetAttribute("aria-atomic"));
        }

        var success = cut.FindAll("[data-slot='sonner-toast']").Single(item => item.GetAttribute("data-type") == "success");
        Assert.Equal("status", success.GetAttribute("role"));
        Assert.Equal("polite", success.GetAttribute("aria-live"));
    }

    [Fact]
    public void Toaster_RendersACustomIconInsteadOfTheVariantGlyph()
    {
        var cut = Render<Toaster>();
        Service.Show("Shipped", new ToastOptions
        {
            Type = ToastType.Success,
            Icon = builder => builder.AddMarkupContent(0, "<svg data-test='custom-icon'></svg>"),
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var toast = cut.Find("[data-slot='sonner-toast']");
        Assert.NotNull(toast.QuerySelector("[data-icon] [data-test='custom-icon']"));
        Assert.Null(toast.QuerySelector("[data-icon] svg:not([data-test='custom-icon'])"));
    }

    [Fact]
    public async Task Toaster_ClickInvokesOnClickWithThePayloadAndKeepsTheToast()
    {
        var cut = Render<Toaster>();
        string? seen = null;
        var clicks = 0;
        Service.Show("Order ready", new ToastOptions
        {
            Duration = TimeSpan.Zero,
            Payload = "order-42",
            OnClick = toast =>
            {
                clicks++;
                seen = toast.Payload as string;
                return Task.CompletedTask;
            },
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        await cut.Find("[data-slot='sonner-toast']").ClickAsync();

        Assert.Equal(1, clicks);
        Assert.Equal("order-42", seen);
        Assert.Single(Service.Toasts);
    }

    [Fact]
    public async Task Toaster_ClickingTheCloseButtonDoesNotInvokeOnClick()
    {
        var cut = Render<Toaster>();
        var clicks = 0;
        var dismissed = 0;
        Service.Show("Saved", new ToastOptions
        {
            OnClick = _ =>
            {
                clicks++;
                return Task.CompletedTask;
            },
            OnDismiss = _ => dismissed++,
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-close']")));
        await cut.Find("[data-slot='sonner-close']").ClickAsync();

        Assert.Equal(0, clicks);
        Assert.Equal(1, dismissed);
        Assert.Empty(cut.FindAll("[data-slot='sonner-toast']"));
        Assert.Empty(Service.Toasts);
    }

    [Fact]
    public async Task Toaster_ClickingTheActionDoesNotInvokeOnClickAndKeepsTheToast()
    {
        var cut = Render<Toaster>();
        string? seen = null;
        var actions = 0;
        var clicks = 0;
        Service.Show("Invite sent", new ToastOptions
        {
            Duration = TimeSpan.Zero,
            ActionLabel = "Undo",
            Payload = "invite-7",
            Action = toast =>
            {
                actions++;
                seen = toast.Payload as string;
                return Task.CompletedTask;
            },
            OnClick = _ =>
            {
                clicks++;
                return Task.CompletedTask;
            },
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-action']")));
        var action = cut.Find("[data-slot='sonner-action']");
        Assert.Equal("button", action.TagName.ToLowerInvariant());
        Assert.Equal("Undo", action.GetAttribute("aria-label"));
        await action.ClickAsync();

        Assert.Equal(1, actions);
        Assert.Equal("invite-7", seen);
        Assert.Equal(0, clicks);
        Assert.Single(Service.Toasts);
    }

    [Fact]
    public void Toaster_CloseButtonCanBeHidden()
    {
        var cut = Render<Toaster>();
        Service.Show("Saved", new ToastOptions { CloseButton = false });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        Assert.Empty(cut.FindAll("[data-slot='sonner-close']"));
    }

    [Fact]
    public async Task Toaster_NonDismissibleToastHasNoCloseButtonAndDoesNotExpire()
    {
        var cut = Render<Toaster>();
        Service.Show("Pinned", new ToastOptions { Dismissible = false, Duration = TimeSpan.FromMilliseconds(40) });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        Assert.Empty(cut.FindAll("[data-slot='sonner-close']"));

        await Task.Delay(400, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(Service.Toasts);
        Assert.Single(cut.FindAll("[data-slot='sonner-toast']"));
    }

    [Fact]
    public void Toaster_UsesTheDurationOfEachToast()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60_000));
        Service.Show("Short", new ToastOptions { Duration = TimeSpan.FromMilliseconds(80), Type = ToastType.Success });
        Service.Show("Long", new ToastOptions { Duration = TimeSpan.FromSeconds(30), Type = ToastType.Info });

        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("[data-slot='sonner-toast']").Count));
        cut.WaitForAssertion(
            () => Assert.DoesNotContain(cut.FindAll("[data-slot='sonner-toast']"), toast => toast.GetAttribute("data-type") == "success"),
            TimeSpan.FromSeconds(5));

        var remaining = Assert.Single(cut.FindAll("[data-slot='sonner-toast']"));
        Assert.Equal("info", remaining.GetAttribute("data-type"));
    }

    [Fact]
    public void Toaster_UpdateRestartsTheCountdownWithTheNewDuration()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60_000));
        var id = Service.Show("Updating", new ToastOptions { Duration = TimeSpan.FromSeconds(30) });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        Assert.True(Service.Update(id, new ToastOptions { Duration = TimeSpan.FromMilliseconds(80) }));

        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(5));
        Assert.Empty(Service.Toasts);
    }

    [Fact]
    public void Toaster_FallsBackToTheToasterDurationWhenTheToastHasNone()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60));
        Service.Show("Temporary");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(5));
        Assert.Empty(Service.Toasts);
    }

    [Fact]
    public async Task Toaster_PausesTheCountdownWhileHovered()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60_000));
        Service.Show("Hover me", new ToastOptions { Duration = TimeSpan.FromMilliseconds(500) });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var toast = cut.Find("[data-slot='sonner-toast']");
        toast.MouseEnter();

        await Task.Delay(1000, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(Service.Toasts);
        Assert.Single(cut.FindAll("[data-slot='sonner-toast']"));

        toast.MouseLeave();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Toaster_PausesTheCountdownWhileFocused()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60_000));
        Service.Show("Focus me", new ToastOptions { Duration = TimeSpan.FromMilliseconds(500) });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var toast = cut.Find("[data-slot='sonner-toast']");
        toast.Focus();

        await Task.Delay(1000, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(Service.Toasts);

        toast.Blur();
        cut.WaitForAssertion(
            () => Assert.Empty(cut.FindAll("[data-slot='sonner-toast']")),
            TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Toaster_DisposeCancelsTheTimersAndLeavesTheQueueIntact()
    {
        var cut = Render<Toaster>(parameters => parameters.Add(p => p.DurationMilliseconds, 60_000));
        var dismissed = 0;
        Service.Show("Survivor", new ToastOptions
        {
            Duration = TimeSpan.FromMilliseconds(500),
            OnDismiss = _ => dismissed++,
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        cut.Instance.Dispose();

        await Task.Delay(1500, Xunit.TestContext.Current.CancellationToken);
        Assert.Single(Service.Toasts);
        Assert.Equal(0, dismissed);
    }

    [Fact]
    public void Toaster_RendersTheNewestToastFirst()
    {
        var cut = Render<Toaster>();
        Service.Show("First");
        Service.Show("Second");
        Service.Show("Third");

        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll("[data-slot='sonner-toast']").Count));
        var titles = cut.FindAll("[data-slot='sonner-toast'] .font-medium")
            .Select(title => title.TextContent.Trim())
            .ToArray();
        Assert.Equal(["Third", "Second", "First"], titles);
    }

    [Fact]
    public void Toaster_ClickableToastIsKeyboardReachable()
    {
        var cut = Render<Toaster>();
        var clicks = 0;
        Service.Show("Activate me", new ToastOptions
        {
            Duration = TimeSpan.Zero,
            OnClick = _ =>
            {
                clicks++;
                return Task.CompletedTask;
            },
        });

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-toast']")));
        var toast = cut.Find("[data-slot='sonner-toast']");
        Assert.Equal("0", toast.GetAttribute("tabindex"));

        toast.KeyDown(new KeyboardEventArgs { Key = "Enter" });
        toast.KeyDown(new KeyboardEventArgs { Key = " " });
        Assert.Equal(2, clicks);
    }

    [Fact]
    public void Toaster_LegacyActionLabelRendersAsTextWithoutAButton()
    {
        var cut = Render<Toaster>();
        Service.Show("Saved", "Your changes were saved.", "Undo");

        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("[data-slot='sonner-action']")));
        var action = cut.Find("[data-slot='sonner-action']");
        Assert.Equal("div", action.TagName.ToLowerInvariant());
        Assert.Equal("Undo", action.TextContent.Trim());
    }
}
