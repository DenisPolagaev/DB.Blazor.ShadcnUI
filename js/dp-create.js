// The Create page bridge: URL replacement, document-level shortcuts, clipboard and the
// menu-color class swap. Loaded as an ES module; the exported helpers are also exposed as
// `globalThis.dpCreate` so components can fall back to them through IJSRuntime.
//
// This mirrors the small scripts upstream injects (history/random/open-preset/mode-switcher)
// and the MutationObserver part of `design-system-provider.tsx`.

let menuObserver = null;
let menuState = null;
let shortcutHandler = null;

const MENU_SELECTOR = ".cn-menu-target, [data-menu-translucent]";

function isEditableTarget(target) {
  if (!(target instanceof Element)) {
    return false;
  }

  const tag = target.tagName;
  return (
    target.isContentEditable ||
    tag === "INPUT" ||
    tag === "TEXTAREA" ||
    tag === "SELECT"
  );
}

function applyMenuColor() {
  if (!menuState) {
    return;
  }

  const elements = document.querySelectorAll(MENU_SELECTOR);
  if (elements.length === 0) {
    return;
  }

  elements.forEach((element) => {
    element.style.transition = "none";
  });

  elements.forEach((element) => {
    if (element.classList.contains("cn-menu-target")) {
      element.classList.toggle("dark", menuState.inverted);
    }

    if (menuState.translucent) {
      element.classList.add("cn-menu-translucent");
      element.removeAttribute("data-menu-translucent");
    } else if (element.classList.contains("cn-menu-translucent")) {
      element.classList.remove("cn-menu-translucent");
      element.setAttribute("data-menu-translucent", "");
    }
  });

  void document.body.offsetHeight;

  elements.forEach((element) => {
    element.style.transition = "";
  });
}

/**
 * Applies the menu color to every `.cn-menu-target`, including menus rendered later.
 * @param {string} menuColor default | inverted | default-translucent | inverted-translucent
 */
export function initMenuColor(menuColor) {
  disposeMenuColor();

  menuState = {
    inverted: menuColor === "inverted" || menuColor === "inverted-translucent",
    translucent:
      menuColor === "default-translucent" || menuColor === "inverted-translucent",
  };

  applyMenuColor();

  menuObserver = new MutationObserver(() => applyMenuColor());
  menuObserver.observe(document.body, { childList: true, subtree: true });
}

/** Stops observing menu elements. */
export function disposeMenuColor() {
  if (menuObserver) {
    menuObserver.disconnect();
    menuObserver = null;
  }

  menuState = null;
}

/**
 * Replaces the current history entry without a Blazor navigation.
 * @param {string} url absolute path with query string
 */
export function replaceUrl(url) {
  try {
    history.replaceState(history.state, "", url);
  } catch {
    // History is unavailable; the page state still works.
  }
}

/**
 * Copies text to the clipboard, with a textarea fallback for insecure origins.
 * @param {string} text
 */
export async function copyText(text) {
  try {
    if (navigator.clipboard && window.isSecureContext) {
      await navigator.clipboard.writeText(text);
      return true;
    }
  } catch {
    // Fall through to the legacy path.
  }

  try {
    const area = document.createElement("textarea");
    area.value = text;
    area.setAttribute("readonly", "");
    area.style.position = "fixed";
    area.style.opacity = "0";
    document.body.appendChild(area);
    area.select();
    const copied = document.execCommand("copy");
    area.remove();
    return copied;
  } catch {
    return false;
  }
}

/** Reads a localStorage key, or null when storage is unavailable. */
export function getStorage(key) {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

/** Writes a localStorage key. */
export function setStorage(key, value) {
  try {
    localStorage.setItem(key, value);
  } catch {
    // Storage is unavailable (private mode); nothing to persist.
  }
}

/**
 * Installs the document-level shortcuts: Ctrl/Cmd+Z undo, Shift+Ctrl/Cmd+Z redo, `r` random and
 * `R` reset. Inputs, textareas, selects and contenteditable targets are ignored.
 * @param {object} dotNet a DotNetObjectReference with an invokable HandleShortcut(string)
 */
export function listenShortcuts(dotNet) {
  disposeShortcuts();

  // The listener lives on `document` and can outlive the page component (a lost detach call, a
  // circuit that closed before `disposeShortcuts`): a rejected notification is not an error worth
  // surfacing, an unhandled promise rejection is.
  const notify = (action) => {
    try {
      const result = dotNet?.invokeMethodAsync?.("HandleShortcut", action);
      result?.catch?.(() => {});
    } catch {
      // The reference is already disposed: the shortcut simply does nothing.
    }
  };

  shortcutHandler = (event) => {
    if (isEditableTarget(event.target)) {
      return;
    }

    const modifier = event.ctrlKey || event.metaKey;
    const key = event.key;

    if (modifier && key.toLowerCase() === "z") {
      event.preventDefault();
      notify(event.shiftKey ? "redo" : "undo");
      return;
    }

    if (modifier || event.altKey) {
      return;
    }

    if (key === "r") {
      event.preventDefault();
      notify("random");
    } else if (key === "R") {
      event.preventDefault();
      notify("reset");
    }
  };

  document.addEventListener("keydown", shortcutHandler);
}

/** Removes the document-level shortcuts. */
export function disposeShortcuts() {
  if (shortcutHandler) {
    document.removeEventListener("keydown", shortcutHandler);
    shortcutHandler = null;
  }
}

// IJSRuntime fallback surface (the module functions are not global by default).
globalThis.dpCreate = { copyText, replaceUrl, getStorage, setStorage };
