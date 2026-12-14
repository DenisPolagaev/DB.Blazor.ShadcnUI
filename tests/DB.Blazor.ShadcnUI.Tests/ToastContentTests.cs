using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The custom-body toast: <see cref="ToastService.Custom"/> queues a fragment instead of a title,
/// <see cref="Toaster"/> renders it in place of the heading, and an update can swap it.
/// </summary>
public class ToastContentTests : BunitContext
{
    public ToastContentTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton<ToastService>();
    }

    private ToastService Service => Services.GetRequiredService<ToastService>();

    [Fact]
    public void Custom_QueuesAToastWithContentAndNoTitle()
    {
        var id = Service.Custom(builder => builder.AddMarkupContent(0, "<p data-test='custom'>Hello</p>"));

        var toast = Assert.Single(Service.Toasts);
        Assert.Equal(id, toast.Id);
        Assert.Equal(string.Empty, toast.Title);
        Assert.NotNull(toast.Content);
    }

    [Fact]
    public void Custom_RejectsAMissingFragment()
    {
        Assert.Throws<ArgumentNullException>(() =>
        {
            Service.Custom(null!);
        });
    }

    [Fact]
    public void Custom_KeepsTheSuppliedOptions()
    {
        Service.Custom(
            builder => builder.AddMarkupContent(0, "<p>Hello</p>"),
            new ToastOptions { Type = ToastType.Success, Duration = TimeSpan.Zero });

        var toast = Assert.Single(Service.Toasts);
        Assert.Equal(ToastType.Success, toast.Type);
        Assert.Equal(TimeSpan.Zero, toast.Duration);
    }

    [Fact]
    public void Toaster_RendersTheCustomContentInsteadOfTheHeading()
    {
        Service.Custom(builder => builder.AddMarkupContent(0, "<p data-test='custom'>Hello</p>"));

        var cut = Render<Toaster>();

        Assert.Single(cut.FindAll("[data-slot='sonner-content']"));
        Assert.Contains("Hello", cut.Markup);
    }

    [Fact]
    public void Update_ReplacesTheContent()
    {
        var id = Service.Show("Plain toast");
        Assert.Null(Service.Toasts[0].Content);

        Service.Update(id, new ToastOptions
        {
            Content = builder => builder.AddMarkupContent(0, "<p>Replaced</p>"),
        });

        Assert.NotNull(Service.Toasts[0].Content);
    }

    [Fact]
    public void Show_CopiesTheContentFromTheOptions()
    {
        Service.Show("Ignored heading", new ToastOptions
        {
            Content = builder => builder.AddMarkupContent(0, "<p>Body</p>"),
        });

        Assert.NotNull(Assert.Single(Service.Toasts).Content);
    }
}
