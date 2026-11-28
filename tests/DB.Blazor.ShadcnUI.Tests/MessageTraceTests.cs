using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Pins the <c>message</c> and <c>trace</c> families: the <c>data-slot</c>s, the align/status data
/// attributes, the class lists and the trace collapsible (which measures its panel through JS).
/// </summary>
public class MessageTraceTests : BunitContext
{
    public MessageTraceTests()
    {
        // The trace collapsible content imports the JS module and measures itself after render.
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
    }

    [Fact]
    public void MessageGroup_RendersEverySlot()
    {
        var cut = Render<MessageGroup>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<Message>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(message =>
                {
                    message.OpenComponent<MessageAvatar>(0);
                    message.AddAttribute(1, "ChildContent", (RenderFragment)(avatar => avatar.AddContent(0, "AL")));
                    message.CloseComponent();

                    message.OpenComponent<MessageContent>(2);
                    message.AddAttribute(3, "ChildContent", (RenderFragment)(content =>
                    {
                        content.OpenComponent<MessageHeader>(0);
                        content.AddAttribute(1, "ChildContent", (RenderFragment)(header => header.AddContent(0, "Kimi")));
                        content.CloseComponent();

                        content.OpenComponent<MessageFooter>(2);
                        content.AddAttribute(3, "ChildContent", (RenderFragment)(footer => footer.AddContent(0, "12:00")));
                        content.CloseComponent();
                    }));
                    message.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var group = cut.Find("[data-slot='message-group']");
        Assert.Contains("cn-message-group", group.ClassName);
        Assert.Contains("flex-col", group.ClassName);

        var message = cut.Find("[data-slot='message']");
        Assert.Equal("start", message.GetAttribute("data-align"));
        Assert.Contains("cn-message", message.ClassName);
        Assert.Contains("group/message", message.ClassName);
        Assert.Contains("relative", message.ClassName);

        var avatar = cut.Find("[data-slot='message-avatar']");
        Assert.Contains("cn-message-avatar", avatar.ClassName);
        Assert.Contains("rounded-full", avatar.ClassName);

        var content = cut.Find("[data-slot='message-content']");
        Assert.Contains("cn-message-content", content.ClassName);
        Assert.Contains("wrap-break-word", content.ClassName);

        var header = cut.Find("[data-slot='message-header']");
        Assert.Contains("cn-message-header", header.ClassName);
        Assert.Equal("Kimi", header.TextContent.Trim());

        var footer = cut.Find("[data-slot='message-footer']");
        Assert.Contains("cn-message-footer", footer.ClassName);
        // The footer right-aligns itself inside an `align="end"` message through the named group.
        Assert.Contains("group-data-[align=end]/message:justify-end", footer.ClassName);
        Assert.Equal("12:00", footer.TextContent.Trim());
    }

    [Fact]
    public void Message_EndAlignRendersTheRowReverseHook()
    {
        var cut = Render<Message>(parameters => parameters
            .Add(p => p.Align, MessageAlign.End)
            .AddChildContent("Hello"));

        var message = cut.Find("[data-slot='message']");
        Assert.Equal("end", message.GetAttribute("data-align"));
        Assert.Contains("data-[align=end]:flex-row-reverse", message.ClassName);
    }

    [Fact]
    public void Message_ConsumerClassOverridesDefaults()
    {
        var cut = Render<Message>(parameters => parameters
            .Add(p => p.Class, "w-64")
            .AddChildContent("Hello"));

        var className = cut.Find("[data-slot='message']").ClassName ?? string.Empty;
        Assert.Contains("w-64", className.Split(' '));
        Assert.DoesNotContain("w-full", className.Split(' '));
    }

    [Fact]
    public void Trace_RendersEverySlot()
    {
        var cut = Render<Trace>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TraceLine>(0);
                builder.AddAttribute(1, "Status", TraceStatus.Running);
                builder.AddAttribute(2, "ChildContent", (RenderFragment)(line =>
                {
                    line.OpenComponent<TraceIcon>(0);
                    line.AddAttribute(1, "ChildContent", (RenderFragment)(icon =>
                    {
                        icon.OpenComponent<ChevronRightIcon>(0);
                        icon.CloseComponent();
                    }));
                    line.CloseComponent();

                    line.OpenComponent<TraceTitle>(2);
                    line.AddAttribute(3, "ChildContent", (RenderFragment)(title => title.AddContent(0, "Searching")));
                    line.CloseComponent();

                    line.OpenComponent<TraceDescription>(4);
                    line.AddAttribute(5, "ChildContent", (RenderFragment)(description => description.AddContent(0, "1.2s")));
                    line.CloseComponent();
                }));
                builder.CloseComponent();
            }));

        var trace = cut.Find("[data-slot='trace']");
        Assert.Contains("cn-trace", trace.ClassName);
        Assert.Contains("*:has-[>[data-slot=trace-line]]:w-fit", trace.ClassName);

        var line = cut.Find("[data-slot='trace-line']");
        Assert.Equal("running", line.GetAttribute("data-status"));
        Assert.Contains("cn-trace-line", line.ClassName);
        Assert.Contains("data-[status=running]:*:data-[slot=trace-title]:shimmer", line.ClassName);

        var icon = cut.Find("[data-slot='trace-icon']");
        // Decorative glyphs are always hidden from assistive technology.
        Assert.Equal("true", icon.GetAttribute("aria-hidden"));
        Assert.Contains("cn-trace-icon", icon.ClassName);
        Assert.Contains("[&_svg]:pointer-events-none", icon.ClassName);

        var title = cut.Find("[data-slot='trace-title']");
        Assert.Contains("cn-trace-title", title.ClassName);
        Assert.Contains("motion-reduce:shimmer-none", title.ClassName);
        Assert.Equal("Searching", title.TextContent.Trim());

        var description = cut.Find("[data-slot='trace-description']");
        Assert.Contains("cn-trace-description", description.ClassName);
        Assert.Contains("tabular-nums", description.ClassName);
        Assert.Equal("1.2s", description.TextContent.Trim());
    }

    [Fact]
    public void TraceLine_ErrorStatusMarksDestructiveAndOmitsAnUnsetStatus()
    {
        var error = Render<TraceLine>(parameters => parameters
            .Add(p => p.Status, TraceStatus.Error)
            .AddChildContent("Failed"));

        var line = error.Find("[data-slot='trace-line']");
        Assert.Equal("error", line.GetAttribute("data-status"));
        Assert.Contains("data-[status=error]:text-destructive", line.ClassName);
        Assert.Contains("data-[status=error]:in-[a:hover,button:hover]:text-destructive", line.ClassName);

        var plain = Render<TraceLine>(parameters => parameters.AddChildContent("Neutral"));
        Assert.Null(plain.Find("[data-slot='trace-line']").GetAttribute("data-status"));
    }

    [Fact]
    public void Trace_ConsumerClassOverridesDefaults()
    {
        var cut = Render<Trace>(parameters => parameters
            .Add(p => p.Class, "w-1/2")
            .AddChildContent("Body"));

        var className = cut.Find("[data-slot='trace']").ClassName ?? string.Empty;
        Assert.Contains("w-1/2", className.Split(' '));
        Assert.DoesNotContain("w-full", className.Split(' '));
    }

    [Fact]
    public void TraceCollapsible_TogglesTriggerAndAnimatesTheMeasuredContent()
    {
        var cut = Render<TraceCollapsible>(parameters => parameters
            .AddChildContent(builder =>
            {
                builder.OpenComponent<TraceCollapsibleTrigger>(0);
                builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger => trigger.AddContent(0, "Shell")));
                builder.CloseComponent();

                builder.OpenComponent<TraceCollapsibleContent>(2);
                builder.AddAttribute(3, "Class", "mt-7");
                builder.AddAttribute(4, "ChildContent", (RenderFragment)(content => content.AddContent(0, "Command output")));
                builder.CloseComponent();
            }));

        var root = cut.Find("[data-slot='trace-collapsible']");
        Assert.Contains("cn-trace-collapsible", root.ClassName);
        Assert.Contains("min-w-0", root.ClassName);
        Assert.Contains("flex-col", root.ClassName);

        var trigger = cut.Find("[data-slot='trace-collapsible-trigger']");
        // Upstream renders a real button, so the label and chevron share a row and the trigger is
        // keyboard-operable (the port's renderless CollapsibleTrigger would stack them).
        Assert.Equal("BUTTON", trigger.TagName);
        Assert.False(trigger.HasAttribute("style"));
        Assert.Equal("false", trigger.GetAttribute("aria-expanded"));
        Assert.Contains("cn-trace-collapsible-trigger", trigger.ClassName);
        Assert.Contains("group/trace-collapsible-trigger", trigger.ClassName);
        Assert.Contains(
            "group-aria-expanded/trace-collapsible-trigger:rotate-90",
            cut.Find("[data-slot='trace-icon']").ClassName);

        Assert.Empty(cut.FindAll("[data-slot='trace-collapsible-content']"));

        trigger.Click();

        Assert.Equal("true", cut.Find("[data-slot='trace-collapsible-trigger']").GetAttribute("aria-expanded"));

        var content = cut.Find("[data-slot='trace-collapsible-content']");
        Assert.Equal("open", content.GetAttribute("data-state"));
        Assert.Contains("cn-trace-collapsible-content", content.ClassName);
        Assert.Contains("data-open:animate-accordion-down", content.ClassName);
        Assert.Contains("data-closed:animate-accordion-up", content.ClassName);

        var inner = cut.Find("[data-slot='trace-collapsible-content-inner']");
        Assert.Contains("cn-trace-collapsible-content-inner", inner.ClassName);
        Assert.Contains("mt-7", inner.ClassName);
        // The tsx puts the consumer's className on the inner element, not the animated outer one.
        Assert.DoesNotContain("mt-7", content.ClassName);
        Assert.Equal("Command output", inner.TextContent.Trim());
    }
}
