// DB.Blazor.ShadcnUI — page stack behaviour for CommandStack.
//
// The C# component owns the page history and mirrors the active page onto the stack root as
// `data-page` and `data-depth`. This module only translates the gestures the primitive expects
// (Escape, Backspace on an empty input, Alt+ArrowLeft) into one .NET callback, and keeps the
// inactive pages out of cmdk's client-side results.
//
// Why the second job exists: bindCommand (dp-shadcn.js) filters every `[cmdk-item]` under the
// cmdk root by `display:none`, regardless of the page it belongs to. An item on a hidden page
// would therefore still be highlighted by ArrowDown and still count for the empty state. The
// stack root wraps the cmdk root, so this module can hide those items after the built-in filter
// and re-apply the search only to the active page.

const stackBindings = new WeakMap();

function activePage(root) {
  return root.dataset.page ?? "";
}

function canGoBack(root) {
  return Number.parseInt(root.dataset.depth ?? "1", 10) > 1;
}

function requestBack(root, entry) {
  if (!canGoBack(root) || !entry.dotnet) {
    return false;
  }

  try {
    const call = entry.dotnet.invokeMethodAsync("OnBackRequested");
    call?.catch?.(() => {});
  } catch {
    // A disconnected circuit: Blazor is gone and there is nothing to pop.
  }
  return true;
}

function pageOf(item) {
  return item.closest?.('[data-slot="command-page"]') ?? null;
}

function matchesSearch(item, search) {
  const value = (item.getAttribute("data-value") ?? item.textContent ?? "").trim().toLowerCase();
  const keywords = (item.getAttribute("data-keywords") ?? "").toLowerCase();
  return value.includes(search) || (keywords.length > 0 && keywords.includes(search));
}

function visibleItems(root) {
  return Array.from(root.querySelectorAll("[cmdk-item]")).filter(
    (item) =>
      item.style.display !== "none" &&
      item.getAttribute("data-disabled") !== "true" &&
      item.getAttribute("aria-disabled") !== "true",
  );
}

function selectItem(root, item) {
  const previous = root.querySelector('[cmdk-item][data-selected="true"]');
  if (previous && previous !== item) {
    previous.dataset.selected = "false";
    previous.setAttribute("aria-selected", "false");
  }

  const input = root.querySelector("[cmdk-input]");
  if (!item) {
    input?.removeAttribute("aria-activedescendant");
    return;
  }

  item.dataset.selected = "true";
  item.setAttribute("aria-selected", "true");
  if (input && item.id) {
    input.setAttribute("aria-activedescendant", item.id);
  }
}

/** Re-applies the stack's visibility rules after a page change or a keystroke. */
export function syncCommandStack(root) {
  if (!root) {
    return;
  }

  const entry = stackBindings.get(root);
  if (!entry || entry.applying) {
    return;
  }

  entry.applying = true;
  try {
    const page = activePage(root);
    const cmdkRoot = root.querySelector("[cmdk-root]");
    const input = root.querySelector("[cmdk-input]");
    const search = (input?.value ?? "").trim().toLowerCase();
    const filtering = cmdkRoot?.dataset.shouldFilter !== "false" && search.length > 0;

    for (const item of root.querySelectorAll("[cmdk-item]")) {
      const section = pageOf(item);
      const inactive = section !== null && section.dataset.page !== page;
      if (inactive) {
        item.dataset.stackHidden = "true";
        if (item.style.display !== "none") {
          item.style.display = "none";
        }
        continue;
      }

      delete item.dataset.stackHidden;
      const matches = !filtering || matchesSearch(item, search);
      const display = matches ? "" : "none";
      if (item.style.display !== display) {
        item.style.display = display;
      }
    }

    for (const group of root.querySelectorAll("[cmdk-group]")) {
      const hasVisibleItem = Array.from(group.querySelectorAll("[cmdk-item]")).some(
        (item) => item.style.display !== "none",
      );
      const display = hasVisibleItem ? "" : "none";
      if (group.style.display !== display) {
        group.style.display = display;
      }
    }

    const empty = root.querySelector("[cmdk-empty]");
    if (empty) {
      const hasVisibleItem = Array.from(root.querySelectorAll("[cmdk-item]")).some(
        (item) => item.style.display !== "none",
      );
      const display = hasVisibleItem ? "none" : "";
      if (empty.style.display !== display) {
        empty.style.display = display;
      }
      empty.hidden = hasVisibleItem;
    }

    // cmdk filtered every page; if the highlighted item just disappeared (or belongs to the page
    // we left), move the highlight to the first visible row of the active page.
    const selected = root.querySelector('[cmdk-item][data-selected="true"]');
    if (!selected || selected.dataset.stackHidden === "true" || selected.style.display === "none") {
      selectItem(root, visibleItems(root)[0] ?? null);
    }
  } finally {
    entry.applying = false;
  }
}

function scheduleSync(root) {
  const entry = stackBindings.get(root);
  if (!entry || entry.scheduled) {
    return;
  }

  entry.scheduled = true;
  queueMicrotask(() => {
    entry.scheduled = false;
    syncCommandStack(root);
  });
}

/**
 * Binds the stack gestures of `root` (`[data-slot="command-stack"]`) to `dotnet` and starts
 * watching the rendered pages. Safe to call again: the same root only takes the latest dotnet.
 */
export function bindCommandStack(root, dotnet) {
  if (!root) {
    return;
  }

  const existing = stackBindings.get(root);
  if (existing) {
    existing.dotnet = dotnet;
    syncCommandStack(root);
    return;
  }

  const entry = {
    dotnet,
    observer: null,
    scheduled: false,
    applying: false,
    onKeyDown: null,
    onInput: null,
    onKeyUp: null,
  };
  stackBindings.set(root, entry);

  entry.onKeyDown = (event) => {
    if (!canGoBack(root)) {
      return;
    }

    if (event.key === "Escape") {
      event.preventDefault();
      event.stopPropagation();
      requestBack(root, entry);
      return;
    }

    const input = root.querySelector("[cmdk-input]");
    if (
      event.key === "Backspace" &&
      input !== null &&
      document.activeElement === input &&
      (input.value ?? "") === ""
    ) {
      event.preventDefault();
      requestBack(root, entry);
      return;
    }

    if (event.altKey && event.key === "ArrowLeft") {
      event.preventDefault();
      requestBack(root, entry);
    }
  };

  entry.onInput = () => scheduleSync(root);
  entry.onKeyUp = () => scheduleSync(root);

  // Capture phase: Escape/Backspace must reach the stack before cmdk's own bubble handlers.
  root.addEventListener("keydown", entry.onKeyDown, true);
  root.addEventListener("input", entry.onInput, true);
  root.addEventListener("keyup", entry.onKeyUp, true);

  entry.observer = new MutationObserver(() => scheduleSync(root));
  entry.observer.observe(root, {
    subtree: true,
    childList: true,
    attributes: true,
    attributeFilter: ["data-page", "data-depth"],
  });

  syncCommandStack(root);
}

/** Releases the listeners and the observer of `root`; safe to call twice. */
export function unbindCommandStack(root) {
  const entry = root ? stackBindings.get(root) : null;
  if (!entry) {
    return;
  }

  root.removeEventListener("keydown", entry.onKeyDown, true);
  root.removeEventListener("input", entry.onInput, true);
  root.removeEventListener("keyup", entry.onKeyUp, true);
  entry.observer?.disconnect();
  entry.observer = null;
  entry.dotnet = null;
  stackBindings.delete(root);
}
