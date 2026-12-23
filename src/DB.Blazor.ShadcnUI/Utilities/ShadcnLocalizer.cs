using System.Globalization;
using System.Resources;

namespace DB.Blazor.ShadcnUI;

/// <summary>
/// The library's UI-string localizer. Every label and <c>aria-*</c> a component renders goes through
/// this class, so a host can translate the whole toolkit by setting <see cref="Culture"/> (or by
/// calling <see cref="UseCurrentCulture"/> once per request in Blazor Server).
/// </summary>
/// <remarks>
/// <para>
/// English is the default on purpose: the component tests pin the shipped markup, and a machine or
/// CI runner whose UI culture is Russian must not change what the library renders unless the host
/// explicitly asks for it. Hosts that want the request culture call <see cref="UseCurrentCulture"/>
/// from their layout/startup, assign <see cref="Culture"/> themselves, or set
/// <see cref="CultureInfo.DefaultThreadCurrentUICulture"/> for the whole app (the last one also
/// survives Blazor WebAssembly's render dispatches, where an ambient value does not).
/// </para>
/// <para>
/// Keys are the English source strings, so a missing translation falls back to the key and a new
/// component can be localized incrementally: <c>ShadcnLocalizer.Format("Page {0} of {1}", …)</c>
/// renders English until the same key is added to each <c>.resx</c>.
/// </para>
/// </remarks>
public static class ShadcnLocalizer
{
    private static readonly ResourceManager Resources = new(
        "DB.Blazor.ShadcnUI.Resources.ShadcnStrings",
        typeof(ShadcnLocalizer).Assembly);

    private static readonly AsyncLocal<CultureInfo?> AmbientCulture = new();

    private static readonly CultureInfo EnglishCulture = CultureInfo.GetCultureInfo("en");

    /// <summary>The culture used by every component; <c>null</c> means English.</summary>
    /// <remarks>
    /// The value is ambient (<see cref="AsyncLocal{T}"/>), not process-global: two Blazor Server
    /// circuits that call <see cref="UseCurrentCulture"/> from different requests must not overwrite
    /// each other. A host that needs a different culture per circuit should still set this from the
    /// circuit's own initialization path.
    /// </remarks>
    public static CultureInfo? Culture
    {
        get => AmbientCulture.Value;
        set => AmbientCulture.Value = value;
    }

    /// <summary>
    /// True when <see cref="Culture"/> is an RTL culture. Components that flip an icon or a
    /// direction-dependent class can use it without injecting anything.
    /// </summary>
    public static bool IsRightToLeft => CurrentCulture.TextInfo.IsRightToLeft;

    /// <summary>The effective UI culture: the assigned <see cref="Culture"/>, else the host's
    /// <see cref="CultureInfo.DefaultThreadCurrentUICulture"/>, else English.</summary>
    /// <remarks>
    /// The fallback is not a convenience: an <see cref="AsyncLocal{T}"/> value assigned from a
    /// component does not survive the next Blazor WebAssembly dispatch, so a browser host can only
    /// reach the toolkit through the thread default it already sets for its own resources. Tests and
    /// hosts that never set either still get English.
    /// </remarks>
    public static CultureInfo CurrentCulture =>
        Culture ?? CultureInfo.DefaultThreadCurrentUICulture ?? EnglishCulture;

    /// <summary>Uses the ambient UI culture for every subsequent render.</summary>
    public static void UseCurrentCulture() => Culture = CultureInfo.CurrentUICulture;

    /// <summary>Uses English for every subsequent render (the default).</summary>
    public static void UseEnglish() => Culture = null;

    /// <summary>
    /// Returns the translation for <paramref name="key"/>, or the key itself when the resource is
    /// missing. The lookup uses <see cref="CurrentCulture"/>.
    /// </summary>
    public static string Get(string key) => Get(key, CurrentCulture);

    /// <summary>Returns the translation for <paramref name="key"/> in <paramref name="culture"/>.</summary>
    public static string Get(string key, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(culture);

        return Resources.GetString(key, culture) ?? key;
    }

    /// <summary>Formats the translation of <paramref name="key"/> with one argument.</summary>
    public static string Format(string key, object? arg0) =>
        string.Format(CurrentCulture, Get(key), arg0);

    /// <summary>Formats the translation of <paramref name="key"/> with two arguments.</summary>
    public static string Format(string key, object? arg0, object? arg1) =>
        string.Format(CurrentCulture, Get(key), arg0, arg1);

    /// <summary>Formats the translation of <paramref name="key"/> with three arguments.</summary>
    public static string Format(string key, object? arg0, object? arg1, object? arg2) =>
        string.Format(CurrentCulture, Get(key), arg0, arg1, arg2);

    /// <summary>Formats the translation of <paramref name="key"/> with any number of arguments.</summary>
    public static string Format(string key, params object?[] arguments) =>
        string.Format(CurrentCulture, Get(key), arguments);

    /// <summary>Formats the translation of <paramref name="key"/> with <paramref name="culture"/>.</summary>
    public static string Format(CultureInfo culture, string key, params object?[] arguments)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return string.Format(culture, Get(key, culture), arguments);
    }

    /// <summary>Shorthand for <see cref="Get(string)"/>.</summary>
    public static string L(string key) => Get(key);
}
