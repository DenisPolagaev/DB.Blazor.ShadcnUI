// DB.Blazor.ShadcnUI — the input-mask editing engine.
//
// diceui's `MaskInput` formats a controlled React input on every change. A Blazor input is a native
// element that Blazor owns, so re-writing `value` after a round trip would move the caret and make
// typing lag on Blazor Server. This module formats the element in place, in the same input event,
// before the delegated `@oninput` handler reads it. The .NET formatter (`Utilities/MaskFormatter.cs`)
// is the source of truth for the server-rendered value; this file is its browser twin and must keep
// the same token semantics:
//
//   0  digit            A  letter            *  letter or digit            other  literal
//
// Contract (called from InputMaskBridge, shared by `Input` and `InputGroupInput`):
//   bindInputMask(input, dotnet, options)
//   setInputMask(input, options)
//   unbindInputMask(input, dotnet?)
//
// Behaviour:
//   - `beforeinput` drops insertions that cannot fill a token (or that would overflow the mask),
//     while a composing IME (CJK, dead keys, voice input) is never interrupted;
//   - `input` re-applies the mask and restores the logical caret position, measured as "how many
//     token characters are before the caret", so paste, delete, backspace and mid-string edits all
//     keep the caret where the user expects it;
//   - `paste` is handled explicitly because a programmatic `value` assignment fires no `input`
//     event. The formatted strings are pushed to .NET through the callback reference, which also
//     keeps the model in sync when the host did not attach `@oninput`;
//   - state lives in a `WeakMap` keyed by the element, so an unbound input can be collected;
//   - RTL is detected exactly like `dp-carousel.js`. Caret indices (`selectionStart`/`End`) are
//     logical offsets from the start of the value in both directions, so the formatter uses the
//     same arithmetic in LTR and RTL; the direction only changes how the browser paints the caret.

const maskBindings = new WeakMap();

/** The token characters of the mask alphabet. */
function isToken(character) {
  return character === "0" || character === "A" || character === "*";
}

function isDigit(character) {
  return character >= "0" && character <= "9";
}

function isLetter(character) {
  return /\p{L}/u.test(character);
}

/** True when `character` fills `token` (a literal token never accepts input). */
function accepts(token, character) {
  if (!character) {
    return false;
  }

  if (token === "0") {
    return isDigit(character);
  }

  if (token === "A") {
    return isLetter(character);
  }

  if (token === "*") {
    return isLetter(character) || isDigit(character);
  }

  return false;
}

/** True when the element inherits `direction: rtl` from the page or an ancestor. */
function isRtl(element) {
  const view = element?.ownerDocument?.defaultView;
  return Boolean(view?.getComputedStyle && view.getComputedStyle(element).direction === "rtl");
}

/** Reads the options object the Blazor side sends and drops everything that makes no sense. */
function normalizeOptions(options) {
  const source = options && typeof options === "object" ? options : {};
  return {
    mask: typeof source.mask === "string" ? source.mask : "",
    placeholder:
      typeof source.placeholder === "string" && source.placeholder.length > 0
        ? source.placeholder.charAt(0)
        : "_",
  };
}

/** Number of token positions in a mask (its capacity in unmasked characters). */
function tokenCount(mask) {
  let count = 0;
  for (const character of mask) {
    if (isToken(character)) {
      count++;
    }
  }
  return count;
}

/**
 * Formats `value` with `mask`. Literals are emitted only while source text remains, so a partial
 * value has no trailing separator (`12` stays `12`, the next digit produces `12/3`).
 */
function applyMask(mask, value) {
  if (!mask || !value) {
    return "";
  }

  let result = "";
  let index = 0;

  for (const token of mask) {
    if (isToken(token)) {
      while (index < value.length && !accepts(token, value[index])) {
        index++;
      }

      if (index >= value.length) {
        break;
      }

      result += value[index];
      index++;
      continue;
    }

    if (index >= value.length) {
      break;
    }

    result += token;
  }

  return result;
}

/** Extracts the characters that actually fill tokens (masked or unmasked input). */
function unmask(mask, value) {
  if (!mask || !value) {
    return "";
  }

  let result = "";
  let index = 0;

  for (const token of mask) {
    if (!isToken(token)) {
      if (index >= value.length) {
        break;
      }
      continue;
    }

    while (index < value.length && !accepts(token, value[index])) {
      index++;
    }

    if (index >= value.length) {
      break;
    }

    result += value[index];
    index++;
  }

  return result;
}

/** How many token characters of `value` sit before `caret`. */
function acceptedBefore(value, mask, caret) {
  let tokenIndex = 0;
  let count = 0;
  const limit = Math.min(caret, value.length);

  for (let index = 0; index < limit; index++) {
    while (tokenIndex < mask.length && !isToken(mask[tokenIndex])) {
      tokenIndex++;
    }

    if (tokenIndex >= mask.length) {
      break;
    }

    if (accepts(mask[tokenIndex], value[index])) {
      count++;
      tokenIndex++;
    }
  }

  return count;
}

/** The caret offset in `masked` just after the `accepted`-th token character. */
function caretForAccepted(masked, mask, accepted) {
  if (accepted <= 0) {
    return 0;
  }

  let seen = 0;
  const limit = Math.min(masked.length, mask.length);
  for (let index = 0; index < limit; index++) {
    if (isToken(mask[index])) {
      seen++;
      if (seen === accepted) {
        return index + 1;
      }
    }
  }

  return masked.length;
}

function setCaret(input, position) {
  try {
    input.setSelectionRange(position, position);
  } catch {
    // Some input types (email/number in older engines) refuse selection APIs; the value is still
    // formatted, only the caret stays where the browser put it.
  }
}

/**
 * Rewrites the element value in place. `caret` is the pre-edit logical offset; when omitted the
 * current `selectionStart` is used. Returns true when the DOM value changed.
 */
function reformat(binding, caret) {
  const { input, options } = binding;
  const mask = options.mask;
  if (!mask) {
    return false;
  }

  const raw = input.value ?? "";
  const target = caret === undefined ? input.selectionStart ?? raw.length : caret;
  const masked = applyMask(mask, raw);

  if (masked === raw) {
    return false;
  }

  const accepted = acceptedBefore(raw, mask, target);
  input.value = masked;
  setCaret(input, caretForAccepted(masked, mask, accepted));
  return true;
}

/** Pushes a paste result to .NET, falling back to a synthetic input event without a callback. */
function notifyPaste(binding, masked, unmasked) {
  const { input, dotnet } = binding;

  const fallback = () => {
    try {
      input.dispatchEvent(new Event("input", { bubbles: true }));
    } catch {
      // A detached element cannot dispatch; the value is already correct in the DOM.
    }
  };

  if (dotnet && typeof dotnet.invokeMethodAsync === "function") {
    try {
      const promise = dotnet.invokeMethodAsync("OnMaskPaste", masked, unmasked);
      if (promise && typeof promise.catch === "function") {
        promise.catch(fallback);
      }
    } catch {
      fallback();
    }
    return;
  }

  fallback();
}

/**
 * Binds one input element for the lifetime of the component. Calling it again for the same element
 * removes the previous listeners first, so a mask/placeholder change cannot stack handlers.
 */
export function bindInputMask(input, dotnet, options = {}) {
  if (!input || typeof input.addEventListener !== "function") {
    return;
  }

  unbindInputMask(input);

  const binding = {
    input,
    dotnet: dotnet ?? null,
    options: normalizeOptions(options),
    composing: false,
    rtl: isRtl(input),
    disposed: false,
    onBeforeInput: null,
    onInput: null,
    onPaste: null,
    onCompositionStart: null,
    onCompositionEnd: null,
  };

  binding.onBeforeInput = (event) => {
    if (binding.composing || event.isComposing) {
      return;
    }

    const type = event.inputType ?? "";
    if (!type.startsWith("insert")) {
      return;
    }

    const data = event.data;
    const mask = binding.options.mask;
    if (!data || !mask) {
      return;
    }

    const raw = binding.input.value ?? "";
    const start = binding.input.selectionStart ?? 0;
    const end = binding.input.selectionEnd ?? start;
    // Measure the whole value, not the inserted text: a mask can place tokens in different
    // columns (`00-AA`), so a character that is invalid for the first token may still fill the
    // slot under the caret. Replacing a selection also has to free its characters first.
    const withoutSelection = unmask(mask, raw.slice(0, start) + raw.slice(end)).length;
    const inserted = raw.slice(0, start) + data + raw.slice(end);
    const accepted = unmask(mask, inserted).length;

    // Reject characters that cannot fill a token and insertions past the mask capacity. The
    // `input` listener would undo them anyway; blocking here avoids a one-frame flicker.
    if (accepted <= withoutSelection || accepted > tokenCount(mask)) {
      event.preventDefault();
    }
  };

  binding.onInput = () => {
    if (binding.composing) {
      // The IME owns the composition string until `compositionend`.
      return;
    }

    reformat(binding);
  };

  binding.onPaste = (event) => {
    if (binding.composing) {
      return;
    }

    const mask = binding.options.mask;
    if (!mask) {
      return;
    }

    const text = event.clipboardData?.getData("text") ?? "";
    if (!text) {
      return;
    }

    event.preventDefault();

    const raw = binding.input.value ?? "";
    const start = binding.input.selectionStart ?? 0;
    const end = binding.input.selectionEnd ?? start;
    const inserted = raw.slice(0, start) + text + raw.slice(end);
    const masked = applyMask(mask, inserted);
    const accepted = acceptedBefore(inserted, mask, start + text.length);

    binding.input.value = masked;
    setCaret(binding.input, caretForAccepted(masked, mask, accepted));

    notifyPaste(binding, masked, unmask(mask, masked));
  };

  binding.onCompositionStart = () => {
    binding.composing = true;
  };

  binding.onCompositionEnd = () => {
    binding.composing = false;
    // The committed string is now an ordinary value: format it and keep the logical caret.
    reformat(binding);
  };

  maskBindings.set(input, binding);

  input.addEventListener("beforeinput", binding.onBeforeInput);
  input.addEventListener("input", binding.onInput);
  input.addEventListener("paste", binding.onPaste);
  input.addEventListener("compositionstart", binding.onCompositionStart);
  input.addEventListener("compositionend", binding.onCompositionEnd);

  // The server already rendered the formatted value; this is idempotent and covers a host that
  // writes a raw value after the first render.
  reformat(binding);
}

/** Replaces the options of an existing binding and reformats the current value. */
export function setInputMask(input, options = {}) {
  const binding = maskBindings.get(input);
  if (!binding || binding.disposed) {
    return;
  }

  binding.options = normalizeOptions(options);
  binding.rtl = isRtl(input);
  reformat(binding);
}

/** Removes every listener. A newer component instance can keep an older binding alive. */
export function unbindInputMask(input, dotnet) {
  const binding = maskBindings.get(input);
  if (!binding) {
    return;
  }

  if (dotnet && binding.dotnet && binding.dotnet !== dotnet) {
    return;
  }

  maskBindings.delete(input);
  binding.disposed = true;

  try {
    input.removeEventListener("beforeinput", binding.onBeforeInput);
    input.removeEventListener("input", binding.onInput);
    input.removeEventListener("paste", binding.onPaste);
    input.removeEventListener("compositionstart", binding.onCompositionStart);
    input.removeEventListener("compositionend", binding.onCompositionEnd);
  } catch {
    // The element is already gone (prerender replacement, page teardown).
  }

  binding.dotnet = null;
}
