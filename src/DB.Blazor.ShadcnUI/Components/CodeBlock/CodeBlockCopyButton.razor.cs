using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

public partial class CodeBlockCopyButton : ShadcnComponent
{
    [Inject] private IJSRuntime Js { get; set; } = default!;

    private CancellationTokenSource? _reset;
    private bool _disposed;

    /// <summary>The text written to the clipboard.</summary>
    [Parameter, EditorRequired] public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Terminal prompt to strip from <see cref="Value"/> before copying; when unset, the prompt of
    /// the surrounding terminal <see cref="CodeBlock"/> is used.
    /// </summary>
    [Parameter] public string? Prompt { get; set; }

    /// <summary>Copies the prompt glyphs too; <see langword="false"/> (the default) keeps them out of the clipboard.</summary>
    [Parameter] public bool IncludePrompt { get; set; }

    [CascadingParameter] private CodeBlockContext? Parent { get; set; }

    /// <summary>Whether the consumer supplied <see cref="Prompt"/> on this instance.</summary>
    private bool HasPromptParameter { get; set; }

    /// <summary>The value actually written to the clipboard.</summary>
    /// <remarks>
    /// Without a prompt (or with <see cref="IncludePrompt"/>) this is <see cref="Value"/> verbatim,
    /// which keeps the pre-terminal behaviour byte-identical.
    /// </remarks>
    public string ClipboardValue
    {
        get
        {
            var prompt = EffectivePrompt;
            return IncludePrompt || string.IsNullOrEmpty(prompt) ? Value : TrimPrompt(Value, prompt);
        }
    }

    private string? EffectivePrompt => HasPromptParameter
        ? Prompt
        : Parent?.Variant == CodeBlockVariant.Terminal ? Parent.Prompt : null;

    /// <inheritdoc />
    public override Task SetParametersAsync(ParameterView parameters)
    {
        HasPromptParameter = false;
        foreach (var parameter in parameters)
        {
            if (string.Equals(parameter.Name, nameof(Prompt), StringComparison.Ordinal))
            {
                HasPromptParameter = true;
                break;
            }
        }

        return base.SetParametersAsync(parameters);
    }

    /// <summary>Button variant, <c>ghost</c> like the source.</summary>
    [Parameter] public ButtonVariant Variant { get; set; } = ButtonVariant.Ghost;

    /// <summary>Button size, <c>icon-xs</c> like the source.</summary>
    [Parameter] public ButtonSize Size { get; set; } = ButtonSize.IconXs;

    /// <summary>Disables the button.</summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>Extra click handler (the source's <c>onClick</c>).</summary>
    [Parameter] public EventCallback<MouseEventArgs> OnClick { get; set; }

    /// <summary>How long the copied state is shown (source hard-codes 2000 ms).</summary>
    [Parameter] public int ResetDelayMilliseconds { get; set; } = 2000;

    private bool Copied { get; set; }

    private async Task HandleClickAsync(MouseEventArgs args)
    {
        await OnClick.InvokeAsync(args);
        try
        {
            await Js.InvokeVoidAsync("navigator.clipboard.writeText", ClipboardValue);
            Copied = true;
            StateHasChanged();
            ScheduleReset();
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
            // Clipboard denied / no JS: the button still fires its consumer handler.
        }
    }

    private void ScheduleReset()
    {
        _reset?.Cancel();
        _reset?.Dispose();
        _reset = new CancellationTokenSource();
        _ = ResetAsync(_reset.Token);
    }

    private async Task ResetAsync(CancellationToken token)
    {
        try
        {
            await Task.Delay(ResetDelayMilliseconds, token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (token.IsCancellationRequested || _disposed)
        {
            return;
        }

        Copied = false;
        await InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        _reset?.Cancel();
        _reset?.Dispose();
    }

    /// <summary>Removes a leading prompt (and one following space) from every line.</summary>
    private static string TrimPrompt(string value, string prompt)
    {
        var lines = value.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var start = line.AsSpan().TrimStart().Length;
            var trimmed = line.AsSpan(line.Length - start);
            if (!trimmed.StartsWith(prompt, StringComparison.Ordinal))
            {
                continue;
            }

            trimmed = trimmed[prompt.Length..];
            if (!trimmed.IsEmpty && trimmed[0] == ' ')
            {
                trimmed = trimmed[1..];
            }

            lines[index] = trimmed.ToString();
        }

        return string.Join('\n', lines);
    }
}
