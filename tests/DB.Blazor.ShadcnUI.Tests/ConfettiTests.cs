using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <see cref="Confetti"/> contract: the canvas slot, auto-start versus manual triggers, the
/// particle/spread/origin/colors/shapes options sent to <c>dp-confetti.js</c>, the completion
/// callback and counter, clamping, disposal and class merging.
/// </summary>
public class ConfettiTests : BunitContext
{
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-confetti.js";

    public ConfettiTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private BunitJSModuleInterop SetupModule()
    {
        var module = JSInterop.SetupModule(ModulePath);
        module.SetupVoid("bindConfetti");
        module.SetupVoid("fireConfetti");
        module.SetupVoid("disposeConfetti");
        return module;
    }

    private IRenderedComponent<Confetti> RenderConfetti(
        Action<ComponentParameterCollectionBuilder<Confetti>>? configure = null) =>
        Render<Confetti>(parameters => configure?.Invoke(parameters));

    [Fact]
    public void Confetti_RendersTheCanvasInsideTheRoot()
    {
        var cut = RenderConfetti(parameters => parameters.Add(confetti => confetti.AutoStart, false));

        var root = cut.Find("[data-slot='confetti']");
        Assert.Contains("cn-confetti", root.ClassName);
        Assert.Contains("absolute", root.ClassName);
        Assert.Equal("false", root.GetAttribute("data-auto-start"));
        Assert.Equal("50", root.GetAttribute("data-particle-count"));
        Assert.Equal("0", root.GetAttribute("data-completed-runs"));

        var canvas = cut.Find("canvas[data-slot='confetti-canvas']");
        Assert.Equal("idle", canvas.GetAttribute("data-state"));
        Assert.Equal("true", canvas.GetAttribute("aria-hidden"));
    }

    [Fact]
    public void Confetti_AutoStartFiresOnceAfterBinding()
    {
        var module = SetupModule();
        var cut = RenderConfetti();

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));
        Assert.Single(module.Invocations["bindConfetti"]);

        var options = module.Invocations["fireConfetti"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(50, type.GetProperty("particleCount")!.GetValue(options));
        Assert.Equal(45d, type.GetProperty("spread")!.GetValue(options));
        Assert.Equal(0.5d, type.GetProperty("originX")!.GetValue(options));
        Assert.Equal(0.5d, type.GetProperty("originY")!.GetValue(options));
        Assert.Equal(3d, type.GetProperty("duration")!.GetValue(options));
    }

    [Fact]
    public void Confetti_AutoStartFalseOnlyBinds()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters.Add(confetti => confetti.AutoStart, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindConfetti"]));
        Assert.Empty(module.Invocations["fireConfetti"]);
    }

    [Fact]
    public void Confetti_TriggerChangeFiresBurst()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters.Add(confetti => confetti.AutoStart, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindConfetti"]));
        cut.Render(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Trigger, 1));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));
    }

    [Fact]
    public async Task Confetti_OptionsAreForwardedToTheModule()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.ParticleCount, 120)
            .Add(confetti => confetti.Spread, 90)
            .Add(confetti => confetti.StartVelocity, 60)
            .Add(confetti => confetti.Gravity, 0.8)
            .Add(confetti => confetti.Drift, 0.2)
            .Add(confetti => confetti.Scalar, 1.5)
            .Add(confetti => confetti.OriginX, 0.1)
            .Add(confetti => confetti.OriginY, 0.9)
            .Add(confetti => confetti.Colors, new[] { "#ff0000", "#00ff00" })
            .Add(confetti => confetti.Shapes, new[] { ConfettiShape.Star, ConfettiShape.Circle })
            .Add(confetti => confetti.Duration, TimeSpan.FromSeconds(5))
            .Add(confetti => confetti.Seed, 7));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindConfetti"]));
        await cut.InvokeAsync(() => cut.Instance.FireAsync());

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));

        var options = module.Invocations["fireConfetti"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(120, type.GetProperty("particleCount")!.GetValue(options));
        Assert.Equal(90d, type.GetProperty("spread")!.GetValue(options));
        Assert.Equal(60d, type.GetProperty("startVelocity")!.GetValue(options));
        Assert.Equal(0.8d, type.GetProperty("gravity")!.GetValue(options));
        Assert.Equal(0.2d, type.GetProperty("drift")!.GetValue(options));
        Assert.Equal(1.5d, type.GetProperty("scalar")!.GetValue(options));
        Assert.Equal(0.1d, type.GetProperty("originX")!.GetValue(options));
        Assert.Equal(0.9d, type.GetProperty("originY")!.GetValue(options));
        Assert.Equal(new[] { "#ff0000", "#00ff00" }, (string[])type.GetProperty("colors")!.GetValue(options)!);
        Assert.Equal(new[] { "star", "circle" }, (string[])type.GetProperty("shapes")!.GetValue(options)!);
        Assert.Equal(5d, type.GetProperty("duration")!.GetValue(options));
        Assert.Equal(7, type.GetProperty("seed")!.GetValue(options));
    }

    [Fact]
    public void Confetti_FireParameterFiresOncePerRisingEdge()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Fire, true));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));

        // A re-render with Fire still true must not fire again.
        cut.Render(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Fire, true));
        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));

        // Reset and raise again.
        cut.Render(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Fire, false));
        cut.Render(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Fire, true));

        cut.WaitForAssertion(() => Assert.Equal(2, module.Invocations["fireConfetti"].Count));
    }

    [Fact]
    public void Confetti_OriginRecordWinsOverTheOriginFractions()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.OriginX, 0.2)
            .Add(confetti => confetti.OriginY, 0.3)
            .Add(confetti => confetti.Origin, new ConfettiOrigin(0.8, 0.1)));

        cut.Render(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.OriginX, 0.2)
            .Add(confetti => confetti.OriginY, 0.3)
            .Add(confetti => confetti.Origin, new ConfettiOrigin(0.8, 0.1))
            .Add(confetti => confetti.Trigger, 2));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["fireConfetti"]));
        var options = module.Invocations["fireConfetti"][0].Arguments[1]!;
        var type = options.GetType();
        Assert.Equal(0.8d, type.GetProperty("originX")!.GetValue(options));
        Assert.Equal(0.1d, type.GetProperty("originY")!.GetValue(options));
        Assert.Equal(0.8d, cut.Instance.EffectiveOriginX);
        Assert.Equal(0.1d, cut.Instance.EffectiveOriginY);
    }

    [Fact]
    public void Confetti_ClampsParticleCountAndOriginFractions()
    {
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.ParticleCount, 5000)
            .Add(confetti => confetti.OriginX, 2)
            .Add(confetti => confetti.OriginY, -1));

        Assert.Equal(1000, cut.Instance.EffectiveParticleCount);
        Assert.Equal(1d, cut.Instance.EffectiveOriginX);
        Assert.Equal(0d, cut.Instance.EffectiveOriginY);

        var floor = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.ParticleCount, 0));
        Assert.Equal(1, floor.Instance.EffectiveParticleCount);
    }

    [Fact]
    public async Task Confetti_ImperativeFireSendsTheBurst()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters.Add(confetti => confetti.AutoStart, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindConfetti"]));
        await cut.InvokeAsync(() => cut.Instance.FireAsync());

        Assert.Single(module.Invocations["fireConfetti"]);
    }

    [Fact]
    public async Task Confetti_CompletionAdvancesTheCounterAndRaisesTheCallback()
    {
        var completions = 0;
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.OnCompleted,
                EventCallback.Factory.Create(this, () => completions++)));

        await cut.InvokeAsync(() => cut.Instance.OnConfettiCompleted(1));

        Assert.Equal(1, cut.Instance.CompletedRuns);
        Assert.Equal(1, completions);
        Assert.Equal("1", cut.Find("[data-slot='confetti']").GetAttribute("data-completed-runs"));
    }

    [Fact]
    public async Task Confetti_DisposeTearsDownTheModule()
    {
        var module = SetupModule();
        var cut = RenderConfetti(parameters => parameters.Add(confetti => confetti.AutoStart, false));

        cut.WaitForAssertion(() => Assert.Single(module.Invocations["bindConfetti"]));
        await cut.Instance.DisposeAsync();

        Assert.Single(module.Invocations["disposeConfetti"]);
    }

    [Fact]
    public void Confetti_RendersChildrenAboveTheCanvas()
    {
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .AddChildContent("<button type=\"button\">Celebrate</button>"));

        var content = cut.Find("[data-slot='confetti-content']");
        Assert.Contains("pointer-events-auto", content.ClassName);
        Assert.NotNull(content.QuerySelector("button"));
    }

    [Fact]
    public void Confetti_MergesClassAndForwardsAdditionalAttributes()
    {
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.Class, "rounded-xl")
            .AddUnmatched("data-testid", "fireworks")
            .AddUnmatched("id", "celebrate"));

        var root = cut.Find("[data-slot='confetti']");
        Assert.Contains("cn-confetti", root.ClassName);
        Assert.Contains("rounded-xl", root.ClassName);
        Assert.Equal("fireworks", root.GetAttribute("data-testid"));
        Assert.Equal("celebrate", root.Id);
    }

    [Fact]
    public void Confetti_NormalizesNonFiniteOptions()
    {
        var cut = RenderConfetti(parameters => parameters
            .Add(confetti => confetti.AutoStart, false)
            .Add(confetti => confetti.OriginX, double.NaN)
            .Add(confetti => confetti.OriginY, double.PositiveInfinity)
            .Add(confetti => confetti.Spread, double.NaN));

        Assert.Equal(0.5d, cut.Instance.EffectiveOriginX);
        Assert.Equal(0.5d, cut.Instance.EffectiveOriginY);
    }
}
