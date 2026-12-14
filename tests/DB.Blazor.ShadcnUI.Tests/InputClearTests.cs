using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The opt-in clear button of <see cref="Input"/>: it appears only on a populated, editable field,
/// clears through the normal change callbacks (mask tokens included) and leaves the default DOM
/// untouched when <c>Clearable</c> is off.
/// </summary>
public class InputClearTests : BunitContext
{
    public InputClearTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Clearable_WithoutAValueDoesNotRenderTheButton()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Clearable, true));

        Assert.Empty(cut.FindAll("[data-slot='input-clear']"));
        Assert.Single(cut.FindAll("[data-slot='input-wrapper']"));
    }

    [Fact]
    public void Clearable_WithAValueRendersTheButtonWithTheLocalizedLabel()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.Clearable, true));

        var button = cut.Find("[data-slot='input-clear']");
        Assert.Equal("Clear", button.GetAttribute("aria-label"));
        Assert.Equal("button", button.GetAttribute("type"));
    }

    [Fact]
    public void Clearable_ClickClearsTheValueAndRaisesChanged()
    {
        string? value = "hello";

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Clearable, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, next => value = next)));

        cut.Find("[data-slot='input-clear']").Click();

        Assert.Null(value);
        Assert.Null(cut.Find("input").GetAttribute("value"));
        Assert.Empty(cut.FindAll("[data-slot='input-clear']"));
    }

    [Fact]
    public void Clearable_ClearsTheMaskTokensToo()
    {
        string? value = "123";
        string? unmasked = "123";

        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, value)
            .Add(p => p.Mask, "000")
            .Add(p => p.Clearable, true)
            .Add(p => p.ValueChanged, EventCallback.Factory.Create<string?>(this, next => value = next))
            .Add(p => p.UnmaskedValueChanged, EventCallback.Factory.Create<string?>(this, next => unmasked = next)));

        cut.Find("[data-slot='input-clear']").Click();

        Assert.Null(value);
        Assert.Null(unmasked);
    }

    [Fact]
    public void Clearable_StaysHiddenOnDisabledAndReadOnlyFields()
    {
        var disabled = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.Disabled, true)
            .Add(p => p.Clearable, true));

        Assert.Empty(disabled.FindAll("[data-slot='input-clear']"));

        var readOnly = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ReadOnly, true)
            .Add(p => p.Clearable, true));

        Assert.Empty(readOnly.FindAll("[data-slot='input-clear']"));
    }

    [Fact]
    public void WithoutClearable_TheInputStaysTheOnlyRootElement()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.Class, "max-w-sm"));

        Assert.Single(cut.FindAll("input"));
        Assert.Empty(cut.FindAll("[data-slot='input-wrapper']"));
        Assert.Contains("max-w-sm", cut.Find("input").ClassName);
    }
}
