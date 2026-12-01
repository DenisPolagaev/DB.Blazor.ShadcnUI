// The Create page bridge: URL replacement, document-level shortcuts, clipboard and the
// menu-color class swap. Loaded as an ES module; the exported helpers are also exposed as
// `globalThis.dpCreate` so components can fall back to them through IJSRuntime.
//
// This mirrors the small scripts upstream injects (history/random/open-preset/mode-switcher)
// and the MutationObserver part of `design-system-provider.tsx`.

let menuObserver = null;
let menuState = null;
let menuScope = null;
let shortcutHandler = null;
let shortcutCommandHandler = null;
let forwardedKeyHandler = null;
let previewMessageHandler = null;
let previewParamsHandler = null;

const MENU_SELECTOR = ".cn-menu-target, [data-menu-translucent]";

// The shortcuts must work while the user is reading the preview iframe, so the preview document
// forwards its keys to the host page (same trick as the Typeset designer).
const COMMAND_TYPE = "dp-create-command";
const COMMAND_ACTIONS = new Set(["undo", "redo", "random", "reset"]);

// The preview iframes are kept alive across param changes: the host stores the latest serialized
// state per frame and posts it after the frame loads and whenever the frame reports ready, exactly
// like upstream's `use-iframe-sync` hook. Reloading the src on every picker change would re-boot a
// whole Blazor app inside the frame (hundreds of resources) on each keystroke.
const previewPayloads = new WeakMap();
const previewFrames = new Set();

function postPreviewParams(frame) {
  const payload = previewPayloads.get(frame);
  if (payload === undefined) {
    return;
  }

  try {
    frame.contentWindow?.postMessage(
      { type: "dp-preview-state", payload },
      window.location.origin,
    );
  } catch {
    // The frame navigated away between the lookup and the post; the load listener retries.
  }
}

function ensurePreviewMessageListener() {
  if (previewMessageHandler) {
    return;
  }

  previewMessageHandler = (event) => {
    if (event.origin !== window.location.origin || event.data?.type !== "dp-preview-ready") {
      return;
    }

    previewFrames.forEach((frame) => {
      if (frame.contentWindow === event.source) {
        postPreviewParams(frame);
      }
    });
  };

  window.addEventListener("message", previewMessageHandler);
}

/**
 * Sends the design-system payload to a live preview iframe (no reload).
 * @param {HTMLIFrameElement} frame the preview frame
 * @param {object} payload the root classes, scoped CSS, fonts URL, RTL flag and menu color
 */
export function syncPreview(frame, payload) {
  if (!frame) {
    return;
  }

  previewPayloads.set(frame, payload);

  if (!previewFrames.has(frame)) {
    previewFrames.add(frame);
    const onLoad = () => postPreviewParams(frame);
    frame.dpCreateOnLoad = onLoad;
    frame.addEventListener("load", onLoad);
    ensurePreviewMessageListener();
  }

  postPreviewParams(frame);
}

let previewStateHandler = null;

/**
 * Preview side: applies a payload to the running document. Swapping the root classes, the scoped
 * `<style>` and the fonts link covers tokens, radius, fonts, dark mode, RTL, zoom and the pointer
 * cursor rule, so a picker change never reloads the frame.
 * @param {object} payload the payload produced by CreatePreviewDocument.StatePayload
 */
function applyPreviewState(payload) {
  if (!payload) {
    return;
  }

  const root = document.querySelector('[data-slot="create-preview-root"]');
  if (!root) {
    return;
  }

  if (payload.className) {
    root.className = payload.className;
  }

  if (payload.rtl) {
    root.setAttribute("dir", "rtl");
  } else {
    root.removeAttribute("dir");
  }

  const style = document.getElementById("dp-preview-vars");
  if (style && typeof payload.css === "string") {
    style.textContent = payload.css;
  }

  const fonts = document.getElementById("dp-preview-fonts");
  if (fonts && payload.fontsHref && fonts.getAttribute("href") !== payload.fontsHref) {
    fonts.setAttribute("href", payload.fontsHref);
  }

  if (payload.menuColor) {
    initMenuColor(payload.menuColor);
  }

  // The root class swap can change which menu targets carry their tokens.
  applyMenuColor();
}

/** Preview side: listens for the host's state payloads. */
export function listenPreviewState() {
  disposePreviewState();

  previewStateHandler = (event) => {
    if (event.origin !== window.location.origin || event.source !== window.parent) {
      return;
    }

    if (event.data?.type !== "dp-preview-state") {
      return;
    }

    applyPreviewState(event.data.payload);
  };

  window.addEventListener("message", previewStateHandler);

  // The host may have posted before this module was imported; ask it to send the current state.
  try {
    window.parent?.postMessage({ type: "dp-preview-ready" }, window.location.origin);
  } catch {
    // Same-origin always succeeds.
  }
}

/** Removes the preview-side state listener. */
export function disposePreviewState() {
  if (previewStateHandler) {
    window.removeEventListener("message", previewStateHandler);
    previewStateHandler = null;
  }
}

/** Stops syncing a preview frame (the host component is disposing). */
export function disposePreview(frame) {
  if (!frame) {
    return;
  }

  const onLoad = frame.dpCreateOnLoad;
  if (onLoad) {
    frame.removeEventListener("load", onLoad);
    frame.dpCreateOnLoad = null;
  }

  previewFrames.delete(frame);
  previewPayloads.delete(frame);
}

/**
 * Installs the message listener inside the preview document itself. It forwards every state the
 * host posts to `ApplyPreviewParams` on the page component.
 * @param {object} dotNet a DotNetObjectReference with an invokable ApplyPreviewParams(string)
 */
export function listenPreviewParams(dotNet) {
  disposePreviewParams();

  previewParamsHandler = (event) => {
    if (
      event.origin !== window.location.origin ||
      event.source !== window.parent ||
      event.data?.type !== "dp-design-system-params" ||
      typeof event.data.payload !== "string"
    ) {
      return;
    }

    try {
      dotNet
        ?.invokeMethodAsync?.("ApplyPreviewParams", event.data.payload)
        ?.catch?.(() => {});
    } catch {
      // The page is disposing; the frame is about to reload anyway.
    }
  };

  window.addEventListener("message", previewParamsHandler);

  // The host may have posted before this module was imported (the frame loads and boots its own
  // Blazor app first), so ask it to send the current state again.
  try {
    window.parent?.postMessage({ type: "dp-preview-ready" }, window.location.origin);
  } catch {
    // Same-origin always succeeds; a sandboxed frame simply keeps the rendered state.
  }
}

/** Removes the preview document listener. */
export function disposePreviewParams() {
  if (previewParamsHandler) {
    window.removeEventListener("message", previewParamsHandler);
    previewParamsHandler = null;
  }
}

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

  const root = menuScope ? document.querySelector(menuScope) : document.body;
  if (!root) {
    return;
  }

  const elements = root.querySelectorAll(MENU_SELECTOR);
  if (elements.length === 0) {
    return;
  }

  // The preview re-renders the whole composition on every picker change; only the menus whose
  // state actually differs are touched. Skipping the rest keeps the mutation observer cheap and,
  // most importantly, avoids a forced layout in the middle of every Blazor render.
  const changes = [];
  elements.forEach((element) => {
    const wantsDark = element.classList.contains("cn-menu-target") && menuState.inverted;
    const wantsTranslucent = menuState.translucent;
    const upToDate =
      element.classList.contains("dark") === wantsDark &&
      element.classList.contains("cn-menu-translucent") === wantsTranslucent &&
      element.hasAttribute("data-menu-translucent") === !wantsTranslucent;

    if (!upToDate) {
      changes.push({ element, wantsDark, wantsTranslucent });
    }
  });

  if (changes.length === 0) {
    return;
  }

  changes.forEach(({ element }) => {
    element.style.transition = "none";
  });

  changes.forEach(({ element, wantsDark, wantsTranslucent }) => {
    if (element.classList.contains("cn-menu-target")) {
      element.classList.toggle("dark", wantsDark);
    }

    if (wantsTranslucent) {
      element.classList.add("cn-menu-translucent");
      element.removeAttribute("data-menu-translucent");
    } else {
      element.classList.remove("cn-menu-translucent");
      element.setAttribute("data-menu-translucent", "");
    }
  });

  // Restore the transitions on the next frame instead of reading `offsetHeight`: the swap itself
  // already happened with `transition: none`, so nothing animates, and the main thread never waits
  // for a synchronous style/layout flush (that read was the page's biggest long task).
  requestAnimationFrame(() => {
    changes.forEach(({ element }) => {
      element.style.transition = "";
    });
  });
}

/**
 * Applies the menu color to every `.cn-menu-target`, including menus rendered later.
 * @param {string} menuColor default | inverted | default-translucent | inverted-translucent
 * @param {string} [scope] a CSS selector limiting the menus (the Create chrome uses `.create-page`
 *   so the site header keeps its own menus); omit for the whole document (the preview frame)
 */
export function initMenuColor(menuColor, scope) {
  disposeMenuColor();

  menuState = {
    inverted: menuColor === "inverted" || menuColor === "inverted-translucent",
    translucent:
      menuColor === "default-translucent" || menuColor === "inverted-translucent",
  };
  menuScope = scope || null;

  const root = menuScope ? document.querySelector(menuScope) : document.body;
  if (!root) {
    menuState = null;
    menuScope = null;
    return;
  }

  applyMenuColor();

  // Menus are rendered lazily (a select/combobox popover mounts on open), so only nodes that can
  // carry a menu matter; ignoring the rest keeps a re-render from rescanning the whole document.
  menuObserver = new MutationObserver((mutations) => {
    for (const mutation of mutations) {
      for (const node of mutation.addedNodes) {
        if (node.nodeType !== 1) {
          continue;
        }

        if (node.matches(MENU_SELECTOR) || node.querySelector(MENU_SELECTOR)) {
          applyMenuColor();
          return;
        }
      }
    }
  });
  menuObserver.observe(root, { childList: true, subtree: true });
}

/** Stops observing menu elements. */
export function disposeMenuColor() {
  if (menuObserver) {
    menuObserver.disconnect();
    menuObserver = null;
  }

  menuState = null;
  menuScope = null;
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

  // Keys pressed inside the preview iframe cannot reach this document; the preview page forwards
  // them as messages (see `forwardShortcuts`).
  shortcutCommandHandler = (event) => {
    if (event.origin !== window.location.origin || event.data?.type !== COMMAND_TYPE) {
      return;
    }

    const action = String(event.data.action ?? "");
    if (COMMAND_ACTIONS.has(action)) {
      notify(action);
    }
  };

  window.addEventListener("message", shortcutCommandHandler);
}

/** Removes the document-level shortcuts and the preview key bridge. */
export function disposeShortcuts() {
  if (shortcutHandler) {
    document.removeEventListener("keydown", shortcutHandler);
    shortcutHandler = null;
  }

  if (shortcutCommandHandler) {
    window.removeEventListener("message", shortcutCommandHandler);
    shortcutCommandHandler = null;
  }
}

/**
 * Installs the preview-side key forwarder. Call it from the preview page: it maps the same keys the
 * host listens to and posts them to the parent document.
 */
export function forwardShortcuts() {
  disposeForwardedShortcuts();

  forwardedKeyHandler = (event) => {
    if (event.defaultPrevented || isEditableTarget(event.target)) {
      return;
    }

    const modifier = event.ctrlKey || event.metaKey;
    const key = event.key;
    let action = null;

    if (modifier && key.toLowerCase() === "z") {
      action = event.shiftKey ? "redo" : "undo";
    } else if (!modifier && !event.altKey) {
      if (key === "r") {
        action = "random";
      } else if (key === "R") {
        action = "reset";
      }
    }

    if (!action) {
      return;
    }

    event.preventDefault();

    try {
      window.parent?.postMessage({ type: COMMAND_TYPE, action }, window.location.origin);
    } catch {
      // A cross-origin parent would be unreachable; the in-frame preview still works.
    }
  };

  document.addEventListener("keydown", forwardedKeyHandler);
  // A stable hook for the e2e suite (and for manual debugging): the frame can forward keys.
  document.documentElement.dataset.dpCreateShortcuts = "1";
}

/** Removes the preview-side key forwarder (the frame is disposing). */
export function disposeForwardedShortcuts() {
  if (forwardedKeyHandler) {
    document.removeEventListener("keydown", forwardedKeyHandler);
    forwardedKeyHandler = null;
    delete document.documentElement.dataset.dpCreateShortcuts;
  }
}

// IJSRuntime fallback surface (the module functions are not global by default).
globalThis.dpCreate = { copyText, replaceUrl, getStorage, setStorage };
