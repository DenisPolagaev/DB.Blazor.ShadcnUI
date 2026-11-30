// DB.Blazor.ShadcnUI — pointer drawing for the SignaturePad component.
//
// The canvas is the only place a signature can be captured: the module owns device-pixel-ratio
// sizing, pointer capture, smoothed strokes, the undo stack and the PNG export. It reports the
// final value once per finished stroke (or clear/undo) through
// `DotNet.invokeMethodAsync("OnChanged", dataUrl)`, never the intermediate pointer samples.
//
// The module is idempotent: `bindSignaturePad` unbinds any previous state first, and every helper
// treats an unbound root as a no-op. No global namespace, no dependency: the file is an ES module.

const bindings = new WeakMap();

const CANVAS_SELECTOR = '[data-slot="signature-canvas"]';

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function stateOf(root) {
  return root ? bindings.get(root) : null;
}

function isTransparent(color) {
  if (typeof color !== "string") {
    return true;
  }
  const normalized = color.trim().toLowerCase();
  return !normalized || normalized === "transparent" || normalized === "none";
}

function requestFrame(callback) {
  if (typeof requestAnimationFrame === "function") {
    return requestAnimationFrame(callback);
  }
  return setTimeout(callback, 16);
}

function cancelFrame(handle) {
  if (typeof cancelAnimationFrame === "function") {
    cancelAnimationFrame(handle);
  } else {
    clearTimeout(handle);
  }
}

function isInteractive(state) {
  return !state.options.disabled
    && !state.options.readOnly
    && state.root.getAttribute("data-disabled") !== "true"
    && state.root.getAttribute("data-readonly") !== "true";
}

function pixelSize(state) {
  const rect = state.canvas.getBoundingClientRect();
  const width = Math.max(1, Math.round(rect.width || state.canvas.clientWidth || 1));
  const height = Math.max(1, Math.round(rect.height || state.canvas.clientHeight || 1));
  return { width, height };
}

function resizeCanvas(state) {
  const size = pixelSize(state);
  state.width = size.width;
  state.height = size.height;

  const ratio = typeof window !== "undefined" ? window.devicePixelRatio || 1 : 1;
  state.dpr = ratio;
  const pixelWidth = Math.max(1, Math.round(size.width * ratio));
  const pixelHeight = Math.max(1, Math.round(size.height * ratio));

  if (state.canvas.width !== pixelWidth || state.canvas.height !== pixelHeight) {
    state.canvas.width = pixelWidth;
    state.canvas.height = pixelHeight;
  }

  state.canvas.style.width = `${size.width}px`;
  state.canvas.style.height = `${size.height}px`;
}

function drawStroke(context, stroke, color, width) {
  const points = stroke.points;
  if (!points || points.length === 0) {
    return;
  }

  context.strokeStyle = color;
  context.fillStyle = color;
  context.lineWidth = width;
  context.lineCap = "round";
  context.lineJoin = "round";

  if (points.length === 1) {
    context.beginPath();
    context.arc(points[0].x, points[0].y, Math.max(width / 2, 0.5), 0, Math.PI * 2);
    context.fill();
    return;
  }

  context.beginPath();
  context.moveTo(points[0].x, points[0].y);
  if (points.length === 2) {
    context.lineTo(points[1].x, points[1].y);
  } else {
    for (let index = 1; index < points.length - 1; index += 1) {
      const point = points[index];
      const next = points[index + 1];
      context.quadraticCurveTo(point.x, point.y, (point.x + next.x) / 2, (point.y + next.y) / 2);
    }
    const last = points[points.length - 1];
    context.lineTo(last.x, last.y);
  }
  context.stroke();
}

function draw(state) {
  const context = state.context;
  if (!context) {
    return;
  }

  context.setTransform(state.dpr, 0, 0, state.dpr, 0, 0);
  context.clearRect(0, 0, state.width, state.height);

  if (!isTransparent(state.options.backgroundColor)) {
    context.fillStyle = state.options.backgroundColor;
    context.fillRect(0, 0, state.width, state.height);
  }

  if (state.baseline) {
    const scale = Math.min(
      state.width / state.baseline.naturalWidth,
      state.height / state.baseline.naturalHeight,
    );
    const width = state.baseline.naturalWidth * scale;
    const height = state.baseline.naturalHeight * scale;
    context.drawImage(
      state.baseline,
      (state.width - width) / 2,
      (state.height - height) / 2,
      width,
      height,
    );
  }

  for (const stroke of state.strokes) {
    drawStroke(context, stroke, state.options.strokeColor, state.options.strokeWidth);
  }

  if (state.current) {
    drawStroke(context, state.current, state.options.strokeColor, state.options.strokeWidth);
  }
}

function scheduleDraw(state) {
  if (state.frame) {
    return;
  }
  state.frame = requestFrame(() => {
    state.frame = 0;
    draw(state);
  });
}

function hasInk(state) {
  return state.strokes.length > 0
    || (state.current != null && state.current.points.length > 0)
    || state.baseline != null;
}

function exportDataUrl(state, type) {
  if (!hasInk(state)) {
    return null;
  }

  try {
    return state.canvas.toDataURL(typeof type === "string" && type ? type : "image/png");
  } catch {
    // A tainted canvas (or a browser without the encoder) is an answer, not a crash.
    return null;
  }
}

function notifyValue(state) {
  if (!state.dotnet || typeof state.dotnet.invokeMethodAsync !== "function") {
    return;
  }

  const value = exportDataUrl(state, "image/png");
  try {
    const result = state.dotnet.invokeMethodAsync("OnChanged", value);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function pointFromEvent(state, event) {
  const rect = state.canvas.getBoundingClientRect();
  return {
    x: clamp(event.clientX - rect.left, 0, rect.width),
    y: clamp(event.clientY - rect.top, 0, rect.height),
  };
}

/**
 * Binds one signature pad. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="signature-pad"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `SignaturePad` component.
 * @param {object} options the snapshotted component options.
 */
export function bindSignaturePad(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindSignaturePad(root);

  const canvas = root.querySelector(CANVAS_SELECTOR);
  const context = canvas?.getContext?.("2d");
  if (!canvas || !context) {
    return;
  }

  const state = {
    root,
    canvas,
    context,
    dotnet,
    options: {
      strokeColor: typeof options.strokeColor === "string" && options.strokeColor
        ? options.strokeColor
        : "#000",
      strokeWidth: Math.max(0.25, finite(options.strokeWidth, 2)),
      backgroundColor: typeof options.backgroundColor === "string" && options.backgroundColor
        ? options.backgroundColor
        : "transparent",
      disabled: options.disabled === true,
      readOnly: options.readOnly === true,
    },
    strokes: [],
    current: null,
    baseline: null,
    baselineUrl: typeof options.value === "string" && options.value ? options.value : null,
    drawing: false,
    pointerId: null,
    frame: 0,
    width: 1,
    height: 1,
    dpr: 1,
    resizeObserver: null,
    handlers: {},
  };

  const loadBaseline = () => {
    if (!state.baselineUrl) {
      state.baseline = null;
      return;
    }

    const image = new Image();
    image.addEventListener("load", () => {
      if (state.baselineUrl) {
        state.baseline = image;
        scheduleDraw(state);
      }
    });
    image.addEventListener("error", () => {
      state.baseline = null;
    });
    image.src = state.baselineUrl;
  };

  const startStroke = (event) => {
    if (!isInteractive(state)
      || !event.isPrimary
      || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    if (typeof canvas.setPointerCapture === "function") {
      try {
        canvas.setPointerCapture(event.pointerId);
      } catch {
        /* only a pointer that is no longer active refuses capture */
      }
    }

    const point = pointFromEvent(state, event);
    state.current = { points: [point] };
    state.drawing = true;
    state.pointerId = event.pointerId;
    root.dataset.drawing = "true";
    scheduleDraw(state);
    event.preventDefault();
  };

  const extendStroke = (event) => {
    if (!state.drawing || state.pointerId !== event.pointerId || !state.current) {
      return;
    }

    const samples = typeof event.getCoalescedEvents === "function"
      ? event.getCoalescedEvents()
      : [];
    const events = samples.length > 0 ? samples : [event];

    for (const sample of events) {
      const point = pointFromEvent(state, sample);
      const previous = state.current.points[state.current.points.length - 1];
      if (previous && Math.hypot(point.x - previous.x, point.y - previous.y) < 0.5) {
        continue;
      }
      state.current.points.push(point);
    }

    scheduleDraw(state);
    event.preventDefault();
  };

  const finishStroke = (event, commit) => {
    if (!state.drawing || state.pointerId !== event.pointerId) {
      return;
    }

    const stroke = state.current;
    state.current = null;
    state.drawing = false;
    state.pointerId = null;
    delete root.dataset.drawing;

    if (typeof canvas.hasPointerCapture === "function" && canvas.hasPointerCapture(event.pointerId)) {
      canvas.releasePointerCapture(event.pointerId);
    }

    if (commit && stroke && stroke.points.length > 0) {
      state.strokes.push(stroke);
      draw(state);
      notifyValue(state);
    } else {
      draw(state);
    }

    event.preventDefault();
  };

  const onPointerDown = (event) => startStroke(event);
  const onPointerMove = (event) => extendStroke(event);
  const onPointerUp = (event) => finishStroke(event, true);
  const onPointerCancel = (event) => finishStroke(event, false);
  const onLostCapture = (event) => finishStroke(event, true);

  const onContextMenu = (event) => {
    if (state.drawing) {
      event.preventDefault();
    }
  };

  const onResize = () => {
    resizeCanvas(state);
    draw(state);
  };

  state.handlers = {
    onPointerDown,
    onPointerMove,
    onPointerUp,
    onPointerCancel,
    onLostCapture,
    onContextMenu,
    onResize,
  };

  canvas.addEventListener("pointerdown", onPointerDown);
  canvas.addEventListener("pointermove", onPointerMove);
  canvas.addEventListener("pointerup", onPointerUp);
  canvas.addEventListener("pointercancel", onPointerCancel);
  canvas.addEventListener("lostpointercapture", onLostCapture);
  canvas.addEventListener("contextmenu", onContextMenu);
  canvas.style.touchAction = "none";

  if (typeof ResizeObserver === "function") {
    state.resizeObserver = new ResizeObserver(onResize);
    state.resizeObserver.observe(root);
  } else if (typeof window !== "undefined" && typeof window.addEventListener === "function") {
    window.addEventListener("resize", onResize);
  }

  resizeCanvas(state);
  loadBaseline();
  draw(state);

  bindings.set(root, state);
}

/**
 * Removes every listener and any in-flight frame of a signature pad. Safe for an unbound element.
 *
 * @param {Element} root the `data-slot="signature-pad"` element.
 */
export function unbindSignaturePad(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const { canvas, handlers } = state;
  canvas.removeEventListener("pointerdown", handlers.onPointerDown);
  canvas.removeEventListener("pointermove", handlers.onPointerMove);
  canvas.removeEventListener("pointerup", handlers.onPointerUp);
  canvas.removeEventListener("pointercancel", handlers.onPointerCancel);
  canvas.removeEventListener("lostpointercapture", handlers.onLostCapture);
  canvas.removeEventListener("contextmenu", handlers.onContextMenu);
  canvas.style.touchAction = "";

  if (state.resizeObserver) {
    state.resizeObserver.disconnect();
  } else if (typeof window !== "undefined" && typeof window.removeEventListener === "function") {
    window.removeEventListener("resize", handlers.onResize);
  }

  if (state.frame) {
    cancelFrame(state.frame);
    state.frame = 0;
  }

  delete root.dataset.drawing;
  bindings.delete(root);
}

/** Clears the ink and the history; `notifyDotNet: false` lets .NET own the bound value update. */
export function clearSignature(root, notifyDotNet = true) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.strokes = [];
  state.current = null;
  state.baseline = null;
  state.baselineUrl = null;
  draw(state);

  if (notifyDotNet) {
    notifyValue(state);
  }
}

/**
 * Removes the last stroke (or the loaded baseline when no stroke remains). Returns the new PNG data
 * URL; `notifyDotNet: false` lets .NET apply the returned value itself.
 */
export function undoSignature(root, notifyDotNet = true) {
  const state = stateOf(root);
  if (!state) {
    return null;
  }

  if (state.strokes.length > 0) {
    state.strokes.pop();
  } else if (state.baselineUrl) {
    state.baselineUrl = null;
    state.baseline = null;
  } else {
    return null;
  }

  draw(state);
  const value = exportDataUrl(state, "image/png");
  if (notifyDotNet && state.dotnet && typeof state.dotnet.invokeMethodAsync === "function") {
    try {
      const result = state.dotnet.invokeMethodAsync("OnChanged", value);
      if (result && typeof result.catch === "function") {
        result.catch(() => {});
      }
    } catch {
      /* a disconnected circuit must not break the page */
    }
  }

  return value;
}

/** Replaces the displayed signature with a data URL (or clears it for `null`). */
export function setSignatureValue(root, value) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.strokes = [];
  state.current = null;
  state.baseline = null;
  state.baselineUrl = typeof value === "string" && value ? value : null;

  if (!state.baselineUrl) {
    draw(state);
    return;
  }

  const image = new Image();
  image.addEventListener("load", () => {
    state.baseline = image;
    draw(state);
  });
  image.addEventListener("error", () => {
    state.baseline = null;
    draw(state);
  });
  image.src = state.baselineUrl;
}

/** Exports the current signature (the display canvas already contains the background). */
export function exportSignatureData(root, type = "image/png") {
  const state = stateOf(root);
  return state ? exportDataUrl(state, type) : null;
}

/** The canvas selector, exported so tests and hosts do not duplicate the string. */
export const SIGNATUREPAD_CANVAS_SELECTOR = CANVAS_SELECTOR;
