using Microsoft.AspNetCore.Components;

namespace DB.Blazor.ShadcnUI.Components;

public partial class QuestionnaireActions : ShadcnComponent
{
    private readonly List<QuestionnaireNavigationButton> _buttons = [];
    private QuestionnaireNavigationButton? _rovingTarget;

    /// <summary>The previous / skip / next / submit buttons.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    private string? Classes => MergeClass(
        "cn-questionnaire-actions grid min-h-11 w-full grid-cols-[minmax(0,1fr)_auto_auto] items-center");

    /// <summary>Adds a navigation button to the roving-focus order (document order).</summary>
    internal void Register(QuestionnaireNavigationButton button)
    {
        if (!_buttons.Contains(button))
        {
            _buttons.Add(button);
        }
    }

    /// <summary>Removes a navigation button from the roving-focus order.</summary>
    internal void Unregister(QuestionnaireNavigationButton button)
    {
        if (!_buttons.Remove(button))
        {
            return;
        }

        if (ReferenceEquals(_rovingTarget, button))
        {
            _rovingTarget = null;
        }

        NotifyRovingChanged();
    }

    /// <summary>
    /// True for the single visible, enabled action that carries <c>tabindex="0"</c>. The first
    /// focusable button is the initial stop and the stop follows the button the user focused last.
    /// </summary>
    internal bool IsRovingTarget(QuestionnaireNavigationButton button)
    {
        if (!button.IsFocusable)
        {
            return false;
        }

        var target = _rovingTarget;
        if (target is null || !target.IsFocusable)
        {
            target = _buttons.FirstOrDefault(candidate => candidate.IsFocusable);
            _rovingTarget = target;
        }

        return ReferenceEquals(target, button);
    }

    /// <summary>
    /// Moves focus between the visible, enabled actions. ArrowRight goes forward and ArrowLeft
    /// backward, both wrapping at the ends and skipping hidden and disabled buttons.
    /// </summary>
    internal async Task MoveFocusAsync(QuestionnaireNavigationButton source, string key)
    {
        if (key is not ("ArrowLeft" or "ArrowRight"))
        {
            return;
        }

        var focusable = _buttons.Where(button => button.IsFocusable).ToList();
        if (focusable.Count < 2)
        {
            return;
        }

        var index = focusable.IndexOf(source);
        if (index < 0)
        {
            return;
        }

        var next = key == "ArrowRight"
            ? (index + 1) % focusable.Count
            : (index - 1 + focusable.Count) % focusable.Count;

        if (next == index)
        {
            return;
        }

        _rovingTarget = focusable[next];
        await NotifyRovingChangedAsync();
        await _rovingTarget.FocusAsync();
    }

    private async Task NotifyRovingChangedAsync()
    {
        foreach (var button in _buttons)
        {
            await button.RequestRenderAsync();
        }
    }

    private void NotifyRovingChanged()
    {
        foreach (var button in _buttons)
        {
            button.RequestRender();
        }
    }
}
