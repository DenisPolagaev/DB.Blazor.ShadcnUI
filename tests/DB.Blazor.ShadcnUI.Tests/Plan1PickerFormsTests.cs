using Bunit;
using DB.Blazor.ShadcnUI.Components;
using Microsoft.AspNetCore.Components;
using Xunit;

namespace DB.Blazor.ShadcnUI.Tests;

/// <summary>
/// Plan 1 form-contract additions for the picker/input family: the new <c>Name</c>,
/// <c>Id</c>, <c>Required</c>, <c>ReadOnly</c>, <c>AriaLabel</c>, <c>AutoComplete</c> and
/// <c>InputMode</c> parameters, the Combobox/Cascader loader error callbacks and the
/// <c>AdditionalAttributes</c> precedence rule.
/// </summary>
public class Plan1PickerFormsTests : BunitContext
{
    public Plan1PickerFormsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule(ShadcnJs.ModulePath);
        ShadcnLocalizer.UseEnglish();
    }

    [Fact]
    public void Select_RendersTheAriaLabelAndClearableControl()
    {
        var cut = Render<Select<string>>(parameters => parameters
            .Add(component => component.AriaLabel, "Fruit")
            .Add(component => component.Clearable, true)
            .Add(component => component.DefaultValue, "apple")
            .AddChildContent(SelectTree()));

        var trigger = cut.Find("[data-slot='select-trigger']");
        Assert.Equal("Fruit", trigger.GetAttribute("aria-label"));
        Assert.NotNull(cut.Find("[data-slot='select-clear']"));

        cut.Find("[data-slot='select-clear']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Null(cut.Instance.SelectedValue);
            Assert.Empty(cut.FindAll("[data-slot='select-clear']"));
            Assert.NotNull(cut.Find("[data-slot='select-trigger']").GetAttribute("data-placeholder"));
        });
    }

    [Fact]
    public void Combobox_RendersTheFormContractOnTheRealInput()
    {
        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.Items, ["React"])
            .Add(component => component.Name, "framework")
            .Add(component => component.Id, "framework-input")
            .Add(component => component.Required, true)
            .Add(component => component.AriaLabel, "Framework"));

        var input = cut.Find("input[role='combobox']");
        Assert.Equal("framework-input", input.GetAttribute("id"));
        Assert.Equal("framework", input.GetAttribute("name"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("Framework", input.GetAttribute("aria-label"));
    }

    [Fact]
    public void Combobox_ProviderFailureRaisesLoadErrorShowsErrorTextAndRetries()
    {
        Exception? captured = null;
        var failingCalls = 0;

        var cut = Render<Combobox<string>>(parameters => parameters
            .Add(component => component.DefaultOpen, true)
            .Add(component => component.FilterDelay, 0)
            .Add(component => component.ErrorText, "Options are unavailable")
            .Add(component => component.LoadError, (Exception exception) => captured = exception)
            .Add(component => component.ItemsProvider, (ComboboxItemsQuery query, CancellationToken _) =>
            {
                if (query.Search != "boom")
                {
                    return Task.FromResult(new ComboboxItemsResult<string>(["React"]));
                }

                failingCalls++;
                if (failingCalls == 1)
                {
                    throw new InvalidOperationException("boom");
                }

                return Task.FromResult(new ComboboxItemsResult<string>(["Boom"]));
            }));

        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='combobox-item']")));

        cut.Find("input[role='combobox']").Input("boom");

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(captured);
            Assert.NotEmpty(cut.FindAll("[data-slot='combobox-error']"));
        });
        Assert.Equal("boom", captured!.Message);
        Assert.Equal(1, failingCalls);
        Assert.Contains("Options are unavailable", cut.Find("[data-slot='combobox-error']").TextContent);

        cut.Find("[data-slot='combobox-retry']").Click();

        cut.WaitForAssertion(() =>
        {
            Assert.Equal(2, failingCalls);
            Assert.Contains("Boom", cut.Find("[data-slot='combobox-item']").TextContent);
            Assert.Empty(cut.FindAll("[data-slot='combobox-error']"));
        });
    }

    [Fact]
    public void Cascader_RendersRequiredAndIdAndRaisesLoadError()
    {
        Exception? captured = null;
        var options = new List<CascaderOption<string>>
        {
            new() { Id = "asia", Label = "Asia", Value = "asia", HasChildren = true },
        };

        var cut = Render<Cascader<string>>(parameters => parameters
            .Add(component => component.Options, options)
            .Add(component => component.Id, "destination-trigger")
            .Add(component => component.Required, true)
            .Add(component => component.LoadError, (Exception exception) => captured = exception)
            .Add(component => component.LoadData, (CascaderOption<string> _) =>
                throw new InvalidOperationException("level failed")));

        Assert.Equal("destination-trigger", cut.Find("[data-slot='cascader']").GetAttribute("id"));

        var trigger = cut.Find("[data-slot='cascader-trigger']");
        Assert.Equal("destination-trigger-trigger", trigger.GetAttribute("id"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));

        trigger.Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='cascader-panel']")));
        cut.FindAll("[data-slot='cascader-item']")
            .First(item => item.TextContent.Contains("Asia", StringComparison.Ordinal))
            .Click();

        cut.WaitForAssertion(() =>
        {
            Assert.NotNull(captured);
            Assert.NotEmpty(cut.FindAll("[data-slot='cascader-retry']"));
        });
        Assert.Equal("level failed", captured!.Message);
    }

    [Fact]
    public void ColorPicker_RendersNameRequiredAndId()
    {
        var cut = Render<ColorPicker>(parameters => parameters
            .Add(component => component.Value, "#ff0000")
            .Add(component => component.Name, "color")
            .Add(component => component.Required, true)
            .Add(component => component.Id, "color-trigger"));

        var trigger = cut.Find("[data-slot='color-picker-trigger']");
        Assert.Equal("color-trigger", trigger.GetAttribute("id"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("color", hidden.GetAttribute("name"));
        Assert.Equal("#ff0000", hidden.GetAttribute("value"));
        Assert.True(hidden.HasAttribute("required"));
    }

    [Fact]
    public void SignaturePad_RendersNameRequiredAndId()
    {
        var cut = Render<SignaturePad>(parameters => parameters
            .Add(component => component.Value, "data:image/png;base64,AAAA")
            .Add(component => component.Name, "signature")
            .Add(component => component.Id, "signature-canvas")
            .Add(component => component.Required, true));

        var canvas = cut.Find("[data-slot='signature-canvas']");
        Assert.Equal("signature-canvas", canvas.GetAttribute("id"));
        Assert.Equal("true", canvas.GetAttribute("aria-required"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("signature", hidden.GetAttribute("name"));
        Assert.Equal("data:image/png;base64,AAAA", hidden.GetAttribute("value"));
        Assert.True(hidden.HasAttribute("required"));
    }

    [Fact]
    public void EmojiPicker_RendersNameRequiredAndIdAndReadOnlyBlocksSelection()
    {
        var changes = new List<string?>();
        var cut = Render<EmojiPicker>(parameters => parameters
            .Add(component => component.Name, "emoji")
            .Add(component => component.Id, "emoji-trigger")
            .Add(component => component.Required, true)
            .Add(component => component.ReadOnly, true)
            .Add(component => component.Value, "🎉")
            .Add(component => component.ValueChanged, (string? value) => changes.Add(value)));

        var trigger = cut.Find("[data-slot='emoji-picker-trigger']");
        Assert.Equal("emoji-trigger", trigger.GetAttribute("id"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));
        Assert.Equal("true", trigger.GetAttribute("aria-readonly"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("emoji", hidden.GetAttribute("name"));
        Assert.Equal("🎉", hidden.GetAttribute("value"));
        Assert.True(hidden.HasAttribute("required"));

        cut.Find("[data-slot='emoji-picker-trigger']").Click();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("[data-slot='emoji-picker-item']")));
        cut.Find("[data-slot='emoji-picker-item']").Click();

        Assert.Empty(changes);
        Assert.Equal("🎉", cut.Instance.Value);
    }

    [Fact]
    public void InputOtp_ContractAttributesLandOnTheRealInputAndWinOverSplattedDuplicates()
    {
        var cut = Render<InputOTP>(parameters => parameters
            .Add(component => component.Pattern, "##-##")
            .Add(component => component.Name, "otp")
            .Add(component => component.Required, true)
            .Add(component => component.ReadOnly, true)
            .Add(component => component.AriaLabel, "One-time code")
            .Add(component => component.AutoComplete, "one-time-code")
            .Add(component => component.InputMode, "numeric")
            .Add(component => component.AdditionalAttributes, new Dictionary<string, object>
            {
                ["name"] = "splatted-name",
                ["aria-label"] = "splatted-label",
                ["id"] = "otp-input",
                ["aria-describedby"] = "otp-hint",
            }));

        var input = cut.Find("input");
        Assert.Equal("otp", input.GetAttribute("name"));
        Assert.Equal("otp-input", input.GetAttribute("id"));
        Assert.Equal("One-time code", input.GetAttribute("aria-label"));
        Assert.Equal("otp-hint", input.GetAttribute("aria-describedby"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("one-time-code", input.GetAttribute("autocomplete"));
        Assert.Equal("numeric", input.GetAttribute("inputmode"));
        Assert.Equal("[0-9]{4}", input.GetAttribute("pattern"));
        Assert.True(input.HasAttribute("required"));
        Assert.True(input.HasAttribute("readonly"));
    }

    [Fact]
    public void PhoneInput_RendersRequiredIdAndAutoComplete()
    {
        var cut = Render<PhoneInput>(parameters => parameters
            .Add(component => component.Id, "phone")
            .Add(component => component.Required, true)
            .Add(component => component.AutoComplete, "tel-national"));

        var input = cut.Find("input[data-slot='phone-input-control']");
        Assert.Equal("phone", input.GetAttribute("id"));
        Assert.Equal("true", input.GetAttribute("aria-required"));
        Assert.Equal("tel-national", input.GetAttribute("autocomplete"));
        Assert.True(input.HasAttribute("required"));
    }

    [Fact]
    public void Mention_RendersRequiredIdAndAutoComplete()
    {
        var cut = Render<Mention>(parameters => parameters
            .Add(component => component.Id, "mention")
            .Add(component => component.Required, true)
            .Add(component => component.AutoComplete, "off"));

        var textarea = cut.Find("[data-slot='mention-input']");
        Assert.Equal("mention", textarea.GetAttribute("id"));
        Assert.Equal("true", textarea.GetAttribute("aria-required"));
        Assert.Equal("off", textarea.GetAttribute("autocomplete"));
        Assert.True(textarea.HasAttribute("required"));
    }

    [Fact]
    public void VoiceInput_RendersDisabledReadOnlyNameRequiredAndId()
    {
        var cut = Render<VoiceInput>(parameters => parameters
            .Add(component => component.Id, "voice-input")
            .Add(component => component.Name, "dictation")
            .Add(component => component.Required, true)
            .Add(component => component.ReadOnly, true));

        var root = cut.Find("[data-slot='voice-input']");
        Assert.Equal("voice-input", root.GetAttribute("id"));
        Assert.Equal("true", root.GetAttribute("data-readonly"));

        var button = cut.Find("[data-slot='voice-input-button']");
        Assert.True(button.HasAttribute("disabled"));
        Assert.Equal("true", button.GetAttribute("aria-required"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("dictation", hidden.GetAttribute("name"));
        Assert.True(hidden.HasAttribute("required"));
    }

    [Fact]
    public void VoicePicker_RendersDisabledNameRequiredAndIdAndReadOnlyBlocksSelection()
    {
        var cut = Render<VoicePicker>(parameters => parameters
            .Add(component => component.Voices, new[]
            {
                new VoiceOption("alloy", "Alloy", "en-US", LocalService: false, Default: true),
            })
            .Add(component => component.Id, "voice-trigger")
            .Add(component => component.Name, "voice")
            .Add(component => component.Required, true)
            .Add(component => component.Disabled, true));

        var trigger = cut.Find("[data-slot='voice-picker-trigger']");
        Assert.Equal("voice-trigger", trigger.GetAttribute("id"));
        Assert.True(trigger.HasAttribute("disabled"));
        Assert.Equal("true", trigger.GetAttribute("aria-required"));

        var hidden = cut.Find("input[type='hidden']");
        Assert.Equal("voice", hidden.GetAttribute("name"));
        Assert.True(hidden.HasAttribute("required"));
    }

    [Fact]
    public void FileUpload_RendersIdAndRequired()
    {
        var cut = Render<FileUpload>(parameters => parameters
            .Add(component => component.Id, "attachments")
            .Add(component => component.Required, true));

        var input = cut.Find("input[data-slot='file-upload-input']");
        Assert.Equal("attachments", input.GetAttribute("id"));
        Assert.True(input.HasAttribute("required"));
        Assert.Equal("true", cut.Find("[data-slot='file-upload-dropzone']").GetAttribute("aria-required"));
    }

    [Fact]
    public void AdditionalAttributes_ExplicitClassWinsAndOtherAttributesStillPassThrough()
    {
        var picker = Render<PhoneInput>(parameters => parameters
            .Add(component => component.Class, "explicit-class")
            .Add(component => component.AdditionalAttributes, new Dictionary<string, object>
            {
                ["class"] = "splatted-class",
                ["data-testid"] = "phone-root",
            }));

        var root = picker.Find("[data-slot='phone-input']");
        Assert.Contains("explicit-class", root.ClassName);
        Assert.DoesNotContain("splatted-class", root.ClassName);
        Assert.Equal("phone-root", root.GetAttribute("data-testid"));

        var mention = Render<Mention>(parameters => parameters
            .Add(component => component.Id, "mention")
            .Add(component => component.AdditionalAttributes, new Dictionary<string, object>
            {
                ["id"] = "splatted-id",
                ["aria-describedby"] = "mention-hint",
            }));

        Assert.Equal("mention", mention.Find("[data-slot='mention-input']").GetAttribute("id"));
        var mentionRoot = mention.Find("[data-slot='mention']");
        Assert.Equal("splatted-id", mentionRoot.GetAttribute("id"));
        Assert.Equal("mention-hint", mentionRoot.GetAttribute("aria-describedby"));
    }

    private static RenderFragment SelectTree() => builder =>
    {
        builder.OpenComponent<SelectTrigger>(0);
        builder.AddAttribute(1, "ChildContent", (RenderFragment)(trigger =>
        {
            trigger.OpenComponent<SelectValue>(0);
            trigger.AddAttribute(1, "Placeholder", "Select a fruit");
            trigger.CloseComponent();
        }));
        builder.CloseComponent();

        builder.OpenComponent<SelectContent>(3);
        builder.AddAttribute(4, "ChildContent", (RenderFragment)(content =>
        {
            content.OpenComponent<SelectItem<string>>(0);
            content.AddAttribute(1, "Value", "apple");
            content.AddAttribute(2, "ChildContent", (RenderFragment)(item => item.AddContent(0, "Apple")));
            content.CloseComponent();
        }));
        builder.CloseComponent();
    };
}
