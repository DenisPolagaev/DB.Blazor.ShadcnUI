// DB.Blazor.ShadcnUI — theme persistence and application.
//
// The C# side (ShadcnThemeService) resolves *which* theme is active; this module owns everything
// that only the browser knows: the cookie/localStorage copy, the `style-*` and `dark` classes on
// <html>, `data-contrast`, and the `prefers-color-scheme` media query for `mode=system`.
//
// Storage contract: one JSON value under the `dp-theme` cookie and the same JSON under the
// `dp-theme` localStorage key: {"preset":"nova","mode":"dark","contrast":"more"}. The demo's older
// `dp-style` / `dp-dark` keys are read as a fallback so existing hosts keep their choice.
//
// The file is an ES module: no global namespace, idempotent calls, and no dependency.

const STORAGE_KEY = "dp-theme";
const COOKIE_NAME = "dp-theme";
const COOKIE_MAX_AGE = 60 * 60 * 24 * 365; // one year
const PRESETS = ["nova", "luma", "lyra", "maia", "mira", "rhea", "sera", "vega"];
const MODES = ["light", "dark", "system"];
const CONTRASTS = ["normal", "more", "wcag"];

let lastState = null;
let mediaQuery = null;

function html() {
  return typeof document === "undefined" ? null : document.documentElement;
}

function pick(value, allowed) {
  if (typeof value !== "string") {
    return null;
  }

  const lowered = value.trim().toLowerCase();
  return allowed.includes(lowered) ? lowered : null;
}

function normalize(raw) {
  if (!raw || typeof raw !== "object") {
    return { preset: null, mode: null, contrast: null };
  }

  // Accept both the JSON written by this module and the PascalCase shape a .NET caller passes.
  const preset = pick(raw.preset ?? raw.Preset, PRESETS);
  const mode = pick(raw.mode ?? raw.Mode, MODES);
  const contrast = pick(raw.contrast ?? raw.Contrast, CONTRASTS);
  return { preset, mode, contrast };
}

function readCookie() {
  if (typeof document === "undefined" || typeof document.cookie !== "string") {
    return null;
  }

  for (const part of document.cookie.split(";")) {
    const separator = part.indexOf("=");
    if (separator <= 0) {
      continue;
    }

    const name = part.slice(0, separator).trim();
    if (name === COOKIE_NAME) {
      try {
        return decodeURIComponent(part.slice(separator + 1).trim());
      } catch {
        return null;
      }
    }
  }

  return null;
}

function writeCookie(value) {
  if (typeof document === "undefined") {
    return;
  }

  document.cookie =
    `${COOKIE_NAME}=${encodeURIComponent(value)}; Path=/; Max-Age=${COOKIE_MAX_AGE}; SameSite=Lax`;
}

function deleteCookie() {
  if (typeof document === "undefined") {
    return;
  }

  document.cookie = `${COOKIE_NAME}=; Path=/; Max-Age=0; SameSite=Lax`;
}

function readLocal(key) {
  try {
    return typeof localStorage === "undefined" ? null : localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeLocal(key, value) {
  try {
    if (typeof localStorage !== "undefined") {
      localStorage.setItem(key, value);
    }
  } catch {
    // Safari private mode and blocked storage are not errors worth surfacing.
  }
}

function removeLocal(key) {
  try {
    if (typeof localStorage !== "undefined") {
      localStorage.removeItem(key);
    }
  } catch {
    // Same as writeLocal.
  }
}

function parse(raw) {
  if (!raw) {
    return null;
  }

  try {
    const parsed = JSON.parse(raw);
    const normalized = normalize(parsed);
    return normalized.preset || normalized.mode || normalized.contrast ? normalized : null;
  } catch {
    return null;
  }
}

function legacyState() {
  const style = readLocal("dp-style");
  const dark = readLocal("dp-dark");
  if (!style && dark === null) {
    return null;
  }

  return normalize({
    preset: typeof style === "string" && style.startsWith("style-") ? style.slice(6) : style,
    mode: dark === "1" ? "dark" : dark === "0" ? "light" : null,
    contrast: null,
  });
}

function systemPrefersDark() {
  if (typeof window === "undefined" || typeof window.matchMedia !== "function") {
    return false;
  }

  try {
    return window.matchMedia("(prefers-color-scheme: dark)").matches;
  } catch {
    return false;
  }
}

function ensureMediaListener() {
  if (mediaQuery || typeof window === "undefined" || typeof window.matchMedia !== "function") {
    return;
  }

  try {
    mediaQuery = window.matchMedia("(prefers-color-scheme: dark)");
  } catch {
    mediaQuery = null;
    return;
  }

  const onChange = () => {
    if (lastState && lastState.mode === "system") {
      applyTheme(lastState);
    }
  };

  if (typeof mediaQuery.addEventListener === "function") {
    mediaQuery.addEventListener("change", onChange);
  } else if (typeof mediaQuery.addListener === "function") {
    // Safari before 14.
    mediaQuery.addListener(onChange);
  }
}

/**
 * Reads the persisted theme, falling back to the demo's legacy `dp-style` / `dp-dark` keys.
 * Returns `{ preset, mode, contrast }` with `null` fields when nothing is stored.
 */
export function readTheme() {
  const stored = parse(readCookie()) ?? parse(readLocal(STORAGE_KEY)) ?? legacyState();
  return stored ?? { preset: null, mode: null, contrast: null };
}

/**
 * Applies the theme to <html> and returns whether the resolved mode is dark. It registers the
 * `prefers-color-scheme` listener on the first call, so a later OS change is applied immediately.
 */
export function applyTheme(state) {
  const element = html();
  const normalized = normalize(state);
  const preset = normalized.preset ?? "nova";
  const mode = normalized.mode ?? "system";
  const contrast = normalized.contrast ?? "normal";

  lastState = { preset, mode, contrast };

  if (element) {
    for (const name of PRESETS) {
      element.classList.remove(`style-${name}`);
    }

    element.classList.add(`style-${preset}`);

    const dark = mode === "dark" || (mode === "system" && systemPrefersDark());
    element.classList.toggle("dark", dark);
    element.style.colorScheme = dark ? "dark" : "light";

    if (contrast === "normal") {
      element.removeAttribute("data-contrast");
    } else {
      element.setAttribute("data-contrast", contrast);
    }

    element.setAttribute("data-theme", preset);
    element.setAttribute("data-mode", mode);
  }

  ensureMediaListener();
  return element ? element.classList.contains("dark") : mode === "dark";
}

/**
 * Persists the theme to the cookie and localStorage, then applies it. The cookie is the durable
 * copy (available to a server-side first paint); localStorage is the quick read.
 */
export function writeTheme(state) {
  const normalized = normalize(state);
  const value = {
    preset: normalized.preset ?? "nova",
    mode: normalized.mode ?? "system",
    contrast: normalized.contrast ?? "normal",
  };

  writeCookie(JSON.stringify(value));
  writeLocal(STORAGE_KEY, JSON.stringify(value));
  return applyTheme(value);
}

/** Removes the stored copies. The current classes stay until `applyTheme` is called again. */
export function clearTheme() {
  deleteCookie();
  removeLocal(STORAGE_KEY);
}

/** Returns whether `prefers-color-scheme: dark` currently matches. */
export function prefersDark() {
  return systemPrefersDark();
}
