using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// The optional character counter of <see cref="Input"/>: it renders only when asked for, shows the
/// rendered length with the limit, tracks typing and shares the wrapper with the clear button.
/// </summary>
public class InputCounterTests : BunitContext
{
    public InputCounterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void CharacterCount_ShowsTheLengthAndTheLimit()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ShowCharacterCount, true)
            .Add(p => p.MaxLength, 10));

        Assert.Equal("5 / 10", cut.Find("[data-slot='input-count']").TextContent.Trim());
        Assert.Single(cut.FindAll("[data-slot='input-wrapper']"));
    }

    [Fact]
    public void CharacterCount_WithoutALimitShowsTheLengthOnly()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.ShowCharacterCount, true));

        Assert.Equal("5", cut.Find("[data-slot='input-count']").TextContent.Trim());
    }

    [Fact]
    public void CharacterCount_TracksTyping()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.ShowCharacterCount, true)
            .Add(p => p.MaxLength, 10));

        cut.Find("input").Input(new ChangeEventArgs { Value = "typed" });

        Assert.Equal("5 / 10", cut.Find("[data-slot='input-count']").TextContent.Trim());
    }

    [Fact]
    public void CharacterCount_WithoutTheFlagKeepsThePlainInput()
    {
        var cut = Render<Input>(parameters => parameters.Add(p => p.Value, "hello"));

        Assert.Empty(cut.FindAll("[data-slot='input-count']"));
        Assert.Empty(cut.FindAll("[data-slot='input-wrapper']"));
    }

    [Fact]
    public void CharacterCount_WorksTogetherWithTheClearButton()
    {
        var cut = Render<Input>(parameters => parameters
            .Add(p => p.Value, "hello")
            .Add(p => p.Clearable, true)
            .Add(p => p.ShowCharacterCount, true)
            .Add(p => p.MaxLength, 10));

        cut.Find("[data-slot='input-clear']").Click();

        Assert.Equal("0 / 10", cut.Find("[data-slot='input-count']").TextContent.Trim());
    }
}
