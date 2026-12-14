using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>Field wiring of the InputGroup controls: the group input/textarea uses the field id and ARIA.</summary>
public class InputGroupFieldContextTests : BunitContext
{
    public InputGroupFieldContextTests() => JSInterop.Mode = JSRuntimeMode.Loose;

    [Theory]
    [InlineData("input")]
    [InlineData("textarea")]
    public void GroupControl_ConsumesTheEnclosingField(string kind)
    {
        var cut = Render<Field>(parameters => parameters.AddChildContent(builder =>
        {
            builder.OpenComponent<FieldLabel>(0);
            builder.AddAttribute(1, "ChildContent", (RenderFragment)(label => label.AddContent(0, "Name")));
            builder.CloseComponent();
            if (kind == "input")
            {
                builder.OpenComponent<InputGroupInput>(5);
                builder.AddAttribute(6, "Value", "Ada");
                builder.CloseComponent();
            }
            else
            {
                builder.OpenComponent<InputGroupTextarea>(5);
                builder.AddAttribute(6, "Value", "Ada");
                builder.CloseComponent();
            }

            builder.OpenComponent<FieldDescription>(10);
            builder.AddAttribute(11, "ChildContent", (RenderFragment)(description => description.AddContent(0, "Your name")));
            builder.CloseComponent();
        }));

        cut.WaitForAssertion(() =>
        {
            var control = cut.Find("[data-slot='input-group-control']");
            var label = cut.Find("[data-slot='field-label']");
            Assert.Equal(label.GetAttribute("for"), control.GetAttribute("id"));
            var descriptionId = cut.Find("[data-slot='field-description']").GetAttribute("id");
            Assert.NotNull(descriptionId);
            Assert.Contains(descriptionId!, control.GetAttribute("aria-describedby"));
        });
    }
}
