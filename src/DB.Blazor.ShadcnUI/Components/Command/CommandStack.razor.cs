using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace DB.Blazor.ShadcnUI.Components;

/// <summary>
/// shadcn/ui <c>CommandStack</c> for Blazor: a <see cref="Command"/> whose pages behave like a
/// navigation stack (push on a page item, pop on back).
/// </summary>
/// <remarks>
/// <para>
/// The React component keeps the whole <c>pages</c> array and selection map in a store. Here the
/// only shared state is the page history: <see cref="Page"/> is the controlled current page,
/// <see cref="DefaultPage"/> is the uncontrolled starting page, and every push/pop raises
/// <see cref="PageChanged"/>.
/// </para>
/// <para>
/// Pages stay in the DOM (so their markup is written once) and are hidden with the <c>hidden</c>
/// attribute plus <c>aria-hidden</c> when inactive; <c>dp-command-stack.js</c> keeps their items
/// out of the cmdk keyboard/filter results, because <c>dp-shadcn.js</c> only looks at
/// <c>display:none</c> and would otherwise match items of a hidden page.
/// </para>
/// </remarks>
public partial class CommandStack : ShadcnComponent, IAsyncDisposable
{
    /// <summary>Razor-class-library asset path of the stack module; resolved against the host's base href.</summary>
    private const string ModulePath = "./_content/DB.Blazor.ShadcnUI/dp-command-stack.js";

    private readonly List<string> _pages = [];
    private readonly Dictionary<string, string?> _titles = new(StringComparer.Ordinal);
    private ElementReference _root;
    private IJSObjectReference? _module;
    private DotNetObjectReference<CommandStack>? _self;
    private string _activePage = "root";
    private bool _initialized;
    private bool _disposed;

    [Inject]
    private IJSRuntime Js { get; set; } = default!;

    /// <summary>The controlled current page (<c>@bind-Page</c>); <see langword="null"/> for an uncontrolled stack.</summary>
    [Parameter]
    public string? Page { get; set; }

    /// <summary>Raised with the new page after a push or a pop.</summary>
    [Parameter]
    public EventCallback<string?> PageChanged { get; set; }

    /// <summary>Raised with the new page after an in-page navigation (push or pop).</summary>
    [Parameter]
    public EventCallback<string?> OnNavigate { get; set; }

    /// <summary>Starting page of an uncontrolled stack.</summary>
    [Parameter]
    public string DefaultPage { get; set; } = "root";

    /// <summary>The accessible name forwarded to the command listbox.</summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>The input, list and <see cref="CommandPage"/> children.</summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>The page currently shown.</summary>
    public string ActivePage => _activePage;

    /// <summary>True when there is a page to return to.</summary>
    public bool CanGoBack => _pages.Count > 1;

    /// <summary>Number of pages in the history (1 at the root page).</summary>
    public int Depth => _pages.Count;

    /// <summary>The page history, oldest first.</summary>
    public IReadOnlyList<string> Pages => _pages;

    private string DepthText => Depth.ToString(CultureInfo.InvariantCulture);

    /// <summary>True when <paramref name="page"/> is the page currently shown.</summary>
    public bool IsActive(string? page) => string.Equals(_activePage, page, StringComparison.Ordinal);

    /// <summary>The registered title of <paramref name="page"/>, or its id when it has no title.</summary>
    internal string TitleOf(string page) =>
        _titles.TryGetValue(page, out var title) && !string.IsNullOrWhiteSpace(title) ? title : page;

    /// <summary>
    /// Pushes <paramref name="page"/> onto the history and raises <see cref="PageChanged"/>.
    /// A <see langword="null"/> or empty page and a page that is already active are ignored.
    /// </summary>
    public async Task NavigateAsync(string? page)
    {
        if (string.IsNullOrEmpty(page) || IsActive(page))
        {
            return;
        }

        var index = _pages.IndexOf(page);
        if (index >= 0)
        {
            // Going to a page already in the history rewinds the stack to it.
            _pages.RemoveRange(index + 1, _pages.Count - index - 1);
        }
        else
        {
            _pages.Add(page);
        }

        _activePage = page;
        await PageChanged.InvokeAsync(_activePage);
        await OnNavigate.InvokeAsync(_activePage);
        StateHasChanged();
    }

    /// <summary>Pops the current page and raises <see cref="PageChanged"/>; a no-op at the root.</summary>
    public async Task BackAsync()
    {
        if (!CanGoBack)
        {
            return;
        }

        _pages.RemoveAt(_pages.Count - 1);
        _activePage = _pages[^1];
        await PageChanged.InvokeAsync(_activePage);
        await OnNavigate.InvokeAsync(_activePage);
        StateHasChanged();
    }

    /// <summary>Entry point of <c>dp-command-stack.js</c> for Escape, Backspace and Alt+ArrowLeft.</summary>
    [JSInvokable]
    public Task OnBackRequested() => BackAsync();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (!_initialized)
        {
            _initialized = true;
            _activePage = !string.IsNullOrWhiteSpace(Page)
                ? Page!
                : string.IsNullOrWhiteSpace(DefaultPage) ? "root" : DefaultPage;
            _pages.Add(_activePage);
            return;
        }

        // A controlled page coming from the parent replaces the history; internal pushes already
        // set the same value and therefore do not reset it.
        if (!string.IsNullOrWhiteSpace(Page) && !IsActive(Page))
        {
            _pages.Clear();
            _pages.Add(Page!);
            _activePage = Page!;
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
        {
            return;
        }

        try
        {
            _module ??= await ShadcnJs.ImportAsync(Js, ModulePath);
            if (_module is null)
            {
                // bUnit loose mode without a module setup: the markup is still correct.
                return;
            }

            _self ??= DotNetObjectReference.Create(this);
            await ShadcnJs.InvokeVoidAsync(_module, "bindCommandStack", _root, _self);
        }
        catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
        {
        }
    }

    /// <summary>
    /// Records a page's <see cref="CommandPage.Title"/> so the breadcrumb can show a label instead
    /// of the raw id. Called by <see cref="CommandPage"/> from its parameter set.
    /// </summary>
    internal void RegisterPage(string? page, string? title)
    {
        if (string.IsNullOrEmpty(page))
        {
            return;
        }

        var had = _titles.TryGetValue(page, out var existing);
        if (had && string.Equals(existing, title, StringComparison.Ordinal))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(title))
        {
            if (!had)
            {
                return;
            }

            _titles.Remove(page);
        }
        else
        {
            _titles[page] = title;
        }

        // The breadcrumb is rendered by this component before its pages, so a changed title gets
        // one scheduled pass more. Equal titles do not re-render (no loop).
        _ = InvokeAsync(StateHasChanged);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_module is not null)
        {
            try
            {
                await ShadcnJs.InvokeVoidAsync(_module, "unbindCommandStack", _root);
            }
            catch (Exception exception) when (exception is JSException or InvalidOperationException or JSDisconnectedException or ObjectDisposedException)
            {
            }
        }

        _self?.Dispose();
        GC.SuppressFinalize(this);
    }
}
