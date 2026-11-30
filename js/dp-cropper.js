// DB.Blazor.ShadcnUI — pan / zoom / rotate cropping for the Cropper component.
//
// The browser owns the expensive, high-frequency work: the module paints the transformed image into
// a device-pixel-ratio-aware canvas, moves the crop overlay in CSS pixels and clamps the pan so the
// crop rectangle never leaves the image. No dependency, no global namespace, one ES module.
//
// .NET hears from the module only when an interaction commits (pointer up or the wheel settling)
// through `DotNet.invokeMethodAsync("OnCroppedAsync", dataUrl, x, y, width, height, sourceWidth,
// sourceHeight)`. Public rotate/zoom/reset calls are one-way unless the host asks for an export.

const bindings = new WeakMap();

const ROOT_SELECTOR = '[data-slot="cropper"]';
const CANVAS_SELECTOR = '[data-slot="cropper-canvas"]';
const IMAGE_SELECTOR = '[data-slot="cropper-image"]';
const CROP_SELECTOR = '[data-slot="cropper-crop-area"]';

const CROP_MARGIN = 0.1; // 10% of the canvas stays visible around the crop rectangle.
const MIN_ZOOM = 0.1;
const WHEEL_SETTLE = 220;

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function toRadians(degrees) {
  return (degrees * Math.PI) / 180;
}

function pixelsOf(element) {
  const rect = element?.getBoundingClientRect?.();
  return {
    width: Math.max(1, Math.round(rect?.width ?? element?.clientWidth ?? 1)),
    height: Math.max(1, Math.round(rect?.height ?? element?.clientHeight ?? 1)),
  };
}

function stateOf(root) {
  return root ? bindings.get(root) : null;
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
  return !state.options.disabled && !state.options.readOnly;
}

/** Rotated bounding box of the displayed image at the current zoom. */
function imageExtent(state) {
  const radians = toRadians(state.rotation);
  const cos = Math.abs(Math.cos(radians));
  const sin = Math.abs(Math.sin(radians));
  const width = (cos * state.imageWidth + sin * state.imageHeight) * state.zoom;
  const height = (sin * state.imageWidth + cos * state.imageHeight) * state.zoom;
  return { width, height };
}

/** The largest crop rectangle that fits the canvas and the requested aspect ratio. */
function computeCrop(state) {
  const canvasWidth = state.canvasWidth;
  const canvasHeight = state.canvasHeight;
  const availableWidth = canvasWidth * (1 - CROP_MARGIN);
  const availableHeight = canvasHeight * (1 - CROP_MARGIN);
  const aspect = state.options.aspectRatio > 0
    ? state.options.aspectRatio
    : canvasWidth / canvasHeight;

  let width = Math.min(availableWidth, availableHeight * aspect);
  let height = width / aspect;

  if (height > availableHeight) {
    height = availableHeight;
    width = height * aspect;
  }

  // A tiny canvas (prerender, hidden tab) must still produce a positive box.
  width = Math.max(1, width);
  height = Math.max(1, height);

  state.cropWidth = width;
  state.cropHeight = height;
  state.cropLeft = (canvasWidth - width) / 2;
  state.cropTop = (canvasHeight - height) / 2;

  if (state.cropArea) {
    state.cropArea.style.left = `${state.cropLeft}px`;
    state.cropArea.style.top = `${state.cropTop}px`;
    state.cropArea.style.width = `${width}px`;
    state.cropArea.style.height = `${height}px`;
    state.cropArea.style.transform = "none";
  }
}

function clampPan(state) {
  const extent = imageExtent(state);
  const maxX = Math.max(0, (extent.width - state.cropWidth) / 2);
  const maxY = Math.max(0, (extent.height - state.cropHeight) / 2);
  state.panX = clamp(state.panX, -maxX, maxX);
  state.panY = clamp(state.panY, -maxY, maxY);
}

function resizeCanvas(state) {
  const size = pixelsOf(state.wrapper);
  state.canvasWidth = size.width;
  state.canvasHeight = size.height;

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

function measureImage(state) {
  const image = state.image;
  if (!image || !image.naturalWidth || !image.naturalHeight) {
    return false;
  }

  state.sourceWidth = image.naturalWidth;
  state.sourceHeight = image.naturalHeight;
  // "cover": at zoom 1 the image fills the whole canvas, so a crop always has pixels under it.
  state.baseScale = Math.max(
    state.canvasWidth / state.sourceWidth,
    state.canvasHeight / state.sourceHeight,
  );
  state.imageWidth = state.sourceWidth * state.baseScale;
  state.imageHeight = state.sourceHeight * state.baseScale;
  state.loaded = true;
  return true;
}

function layout(state) {
  resizeCanvas(state);
  measureImage(state);
  computeCrop(state);
  clampPan(state);
}

function draw(state) {
  const context = state.context;
  if (!context) {
    return;
  }

  context.setTransform(state.dpr, 0, 0, state.dpr, 0, 0);
  context.clearRect(0, 0, state.canvasWidth, state.canvasHeight);

  if (!state.loaded) {
    return;
  }

  context.save();
  context.translate(
    state.canvasWidth / 2 + state.panX,
    state.canvasHeight / 2 + state.panY,
  );
  context.rotate(toRadians(state.rotation));
  context.scale(state.zoom, state.zoom);
  context.drawImage(
    state.image,
    -state.imageWidth / 2,
    -state.imageHeight / 2,
    state.imageWidth,
    state.imageHeight,
  );
  context.restore();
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

/** Source-image coordinates covered by the centred crop rectangle. */
function cropGeometry(state) {
  const radians = toRadians(state.rotation);
  const cos = Math.cos(radians);
  const sin = Math.sin(radians);
  const dx = -state.panX;
  const dy = -state.panY;
  const qx = (cos * dx + sin * dy) / state.zoom;
  const qy = (-sin * dx + cos * dy) / state.zoom;
  const centerX = state.sourceWidth / 2 + qx / state.baseScale;
  const centerY = state.sourceHeight / 2 + qy / state.baseScale;
  const width = state.cropWidth / (state.zoom * state.baseScale);
  const height = state.cropHeight / (state.zoom * state.baseScale);

  return {
    x: clamp(centerX - width / 2, 0, Math.max(0, state.sourceWidth - width)),
    y: clamp(centerY - height / 2, 0, Math.max(0, state.sourceHeight - height)),
    width: Math.min(width, state.sourceWidth),
    height: Math.min(height, state.sourceHeight),
  };
}

function exportDataUrl(state, type, quality) {
  if (!state.loaded) {
    return null;
  }

  try {
    const scale = clamp(state.dpr, 1, 3);
    const output = document.createElement("canvas");
    output.width = Math.max(1, Math.round(state.cropWidth * scale));
    output.height = Math.max(1, Math.round(state.cropHeight * scale));
    const context = output.getContext("2d");
    if (!context) {
      return null;
    }

    const mime = typeof type === "string" && type ? type : "image/png";
    if (mime === "image/jpeg" || mime === "image/webp") {
      context.fillStyle = "#ffffff";
      context.fillRect(0, 0, output.width, output.height);
    }

    context.setTransform(scale, 0, 0, scale, 0, 0);
    context.translate(-state.cropLeft, -state.cropTop);
    context.translate(
      state.canvasWidth / 2 + state.panX,
      state.canvasHeight / 2 + state.panY,
    );
    context.rotate(toRadians(state.rotation));
    context.scale(state.zoom, state.zoom);
    context.drawImage(
      state.image,
      -state.imageWidth / 2,
      -state.imageHeight / 2,
      state.imageWidth,
      state.imageHeight,
    );

    const effectiveQuality = Number.isFinite(quality) ? clamp(quality, 0, 1) : undefined;
    return output.toDataURL(mime, effectiveQuality);
  } catch {
    // A cross-origin image without CORS taints the canvas; that is an answer, not a crash.
    return null;
  }
}

function notifyCropped(state) {
  if (!state.loaded || !state.dotnet || typeof state.dotnet.invokeMethodAsync !== "function") {
    return;
  }

  const geometry = cropGeometry(state);
  const dataUrl = exportDataUrl(state, "image/png");

  try {
    const result = state.dotnet.invokeMethodAsync(
      "OnCroppedAsync",
      dataUrl,
      Math.round(geometry.x),
      Math.round(geometry.y),
      Math.round(geometry.width),
      Math.round(geometry.height),
      state.sourceWidth,
      state.sourceHeight,
    );
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function notifyImageError(state, message) {
  if (!state.dotnet || typeof state.dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = state.dotnet.invokeMethodAsync(
      "OnImageErrorAsync",
      message || state.options.labels?.imageFailed || "Could not load the image.",
    );
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function zoomAt(state, targetZoom, clientX, clientY) {
  if (!state.loaded) {
    return;
  }

  const next = clamp(targetZoom, state.options.minZoom, state.options.maxZoom);
  if (Math.abs(next - state.zoom) < 0.0001) {
    return;
  }

  const rect = state.wrapper.getBoundingClientRect();
  const offsetX = (clientX ?? rect.left + rect.width / 2) - rect.left - state.canvasWidth / 2 - state.panX;
  const offsetY = (clientY ?? rect.top + rect.height / 2) - rect.top - state.canvasHeight / 2 - state.panY;
  const radians = toRadians(state.rotation);
  const cos = Math.cos(radians);
  const sin = Math.sin(radians);
  const qx = (cos * offsetX + sin * offsetY) / state.zoom;
  const qy = (-sin * offsetX + cos * offsetY) / state.zoom;

  state.panX += (cos * qx - sin * qy) * (state.zoom - next);
  state.panY += (sin * qx + cos * qy) * (state.zoom - next);
  state.zoom = next;
  clampPan(state);
  scheduleDraw(state);
}

/**
 * Binds one cropper root. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="cropper"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `Cropper` component.
 * @param {object} options the snapshotted component options.
 */
export function bindCropper(root, dotnet, options = {}) {
  if (!root || typeof root.addEventListener !== "function") {
    return;
  }

  unbindCropper(root);

  const wrapper = root.querySelector(CANVAS_SELECTOR);
  const canvas = wrapper?.querySelector("canvas");
  const image = root.querySelector(IMAGE_SELECTOR);
  const cropArea = root.querySelector(CROP_SELECTOR);
  const context = canvas?.getContext?.("2d");
  if (!wrapper || !canvas || !context) {
    return;
  }

  const state = {
    root,
    wrapper,
    canvas,
    context,
    image,
    cropArea,
    dotnet,
    options: {
      aspectRatio: finite(options.aspectRatio, 0),
      minZoom: Math.max(MIN_ZOOM, finite(options.minZoom, 1)),
      maxZoom: Math.max(MIN_ZOOM, finite(options.maxZoom, 4)),
      zoomable: options.zoomable !== false,
      rotatable: options.rotatable !== false,
      disabled: options.disabled === true,
      readOnly: options.readOnly === true,
      labels: options.labels ?? {},
    },
    zoom: 1,
    rotation: finite(options.rotation, 0),
    panX: 0,
    panY: 0,
    sourceWidth: 0,
    sourceHeight: 0,
    imageWidth: 0,
    imageHeight: 0,
    baseScale: 1,
    canvasWidth: 1,
    canvasHeight: 1,
    dpr: 1,
    loaded: false,
    frame: 0,
    drag: null,
    wheelTimer: 0,
    resizeObserver: null,
    handlers: {},
  };

  state.options.maxZoom = Math.max(state.options.maxZoom, state.options.minZoom);
  state.zoom = clamp(finite(options.zoom, 1), state.options.minZoom, state.options.maxZoom);
  state.rotation = ((state.rotation % 360) + 360) % 360;

  const drawNow = () => {
    layout(state);
    draw(state);
  };

  const onPointerDown = (event) => {
    if (!isInteractive(state) || (event.button !== undefined && event.button !== 0)) {
      return;
    }

    if (typeof canvas.setPointerCapture === "function") {
      try {
        canvas.setPointerCapture(event.pointerId);
      } catch {
        /* a pointer that is no longer active refuses capture */
      }
    }

    state.drag = {
      pointerId: event.pointerId,
      startX: event.clientX,
      startY: event.clientY,
      panX: state.panX,
      panY: state.panY,
      moved: false,
    };
    root.dataset.dragging = "true";
    event.preventDefault();
  };

  const onPointerMove = (event) => {
    if (!state.drag || event.pointerId !== state.drag.pointerId) {
      return;
    }

    const deltaX = event.clientX - state.drag.startX;
    const deltaY = event.clientY - state.drag.startY;
    if (Math.abs(deltaX) > 1 || Math.abs(deltaY) > 1) {
      state.drag.moved = true;
    }

    state.panX = state.drag.panX + deltaX;
    state.panY = state.drag.panY + deltaY;
    clampPan(state);
    scheduleDraw(state);
    event.preventDefault();
  };

  const finishDrag = (event, commit) => {
    if (!state.drag || event.pointerId !== state.drag.pointerId) {
      return;
    }

    const moved = state.drag.moved;
    state.drag = null;
    delete root.dataset.dragging;

    if (typeof canvas.hasPointerCapture === "function" && canvas.hasPointerCapture(event.pointerId)) {
      canvas.releasePointerCapture(event.pointerId);
    }

    if (commit && moved) {
      notifyCropped(state);
    }

    event.preventDefault();
  };

  const onPointerUp = (event) => finishDrag(event, true);
  const onPointerCancel = (event) => finishDrag(event, false);

  const onWheel = (event) => {
    if (!isInteractive(state) || !state.options.zoomable) {
      return;
    }

    event.preventDefault();
    const delta = event.deltaMode === 1 ? event.deltaY * 16 : event.deltaY;
    const factor = Math.exp(-delta * 0.0015);
    zoomAt(state, state.zoom * factor, event.clientX, event.clientY);

    if (state.wheelTimer) {
      clearTimeout(state.wheelTimer);
    }
    state.wheelTimer = setTimeout(() => {
      state.wheelTimer = 0;
      notifyCropped(state);
    }, WHEEL_SETTLE);
  };

  const onContextMenu = (event) => {
    if (state.drag) {
      event.preventDefault();
    }
  };

  const onImageLoad = () => {
    drawNow();
  };

  const onImageError = () => {
    state.loaded = false;
    notifyImageError(state);
  };

  const onResize = () => {
    drawNow();
  };

  state.handlers = {
    onPointerDown,
    onPointerMove,
    onPointerUp,
    onPointerCancel,
    onWheel,
    onContextMenu,
    onImageLoad,
    onImageError,
    onResize,
  };

  canvas.addEventListener("pointerdown", onPointerDown);
  canvas.addEventListener("pointermove", onPointerMove);
  canvas.addEventListener("pointerup", onPointerUp);
  canvas.addEventListener("pointercancel", onPointerCancel);
  canvas.addEventListener("wheel", onWheel, { passive: false });
  canvas.addEventListener("contextmenu", onContextMenu);
  canvas.style.touchAction = "none";

  image?.addEventListener("load", onImageLoad);
  image?.addEventListener("error", onImageError);

  if (typeof ResizeObserver === "function") {
    state.resizeObserver = new ResizeObserver(onResize);
    state.resizeObserver.observe(wrapper);
  } else if (typeof window !== "undefined" && typeof window.addEventListener === "function") {
    window.addEventListener("resize", onResize);
  }

  if (image && image.complete && image.naturalWidth > 0) {
    drawNow();
  } else {
    // The wrapper may already have a size before the image arrives; paint the empty canvas now so
    // the crop overlay is placed correctly from the first frame.
    layout(state);
    draw(state);
  }

  bindings.set(root, state);
}

/**
 * Removes every listener and any in-flight frame of a cropper. Safe for an unbound element.
 *
 * @param {Element} root the `data-slot="cropper"` element.
 */
export function unbindCropper(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const { canvas, image, handlers } = state;
  canvas.removeEventListener("pointerdown", handlers.onPointerDown);
  canvas.removeEventListener("pointermove", handlers.onPointerMove);
  canvas.removeEventListener("pointerup", handlers.onPointerUp);
  canvas.removeEventListener("pointercancel", handlers.onPointerCancel);
  canvas.removeEventListener("wheel", handlers.onWheel);
  canvas.removeEventListener("contextmenu", handlers.onContextMenu);
  canvas.style.touchAction = "";
  image?.removeEventListener("load", handlers.onImageLoad);
  image?.removeEventListener("error", handlers.onImageError);

  if (state.resizeObserver) {
    state.resizeObserver.disconnect();
  } else if (typeof window !== "undefined" && typeof window.removeEventListener === "function") {
    window.removeEventListener("resize", handlers.onResize);
  }

  if (state.frame) {
    cancelFrame(state.frame);
    state.frame = 0;
  }
  if (state.wheelTimer) {
    clearTimeout(state.wheelTimer);
    state.wheelTimer = 0;
  }

  delete root.dataset.dragging;
  bindings.delete(root);
}

/** Exports the visible crop; returns `null` when the browser cannot encode the canvas. */
export function getCropDataUrl(root, type = "image/png", quality = 1) {
  const state = stateOf(root);
  return state ? exportDataUrl(state, type, quality) : null;
}

/** Resets zoom to the initial value, rotation to zero and pan to the centre. */
export function resetCropper(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.zoom = clamp(1, state.options.minZoom, state.options.maxZoom);
  state.rotation = 0;
  state.panX = 0;
  state.panY = 0;
  layout(state);
  draw(state);
}

/** Sets an absolute zoom (clamped by the module) and keeps the crop centred. */
export function zoomCropperTo(root, zoom) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.zoom = clamp(finite(zoom, state.zoom), state.options.minZoom, state.options.maxZoom);
  clampPan(state);
  scheduleDraw(state);
}

/** Sets an absolute rotation in degrees. */
export function rotateCropperTo(root, degrees) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.rotation = ((finite(degrees, state.rotation) % 360) + 360) % 360;
  clampPan(state);
  scheduleDraw(state);
}

/** Moves the image by a CSS-pixel delta (the keyboard path). */
export function panCropperBy(root, deltaX, deltaY) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.panX += finite(deltaX, 0);
  state.panY += finite(deltaY, 0);
  clampPan(state);
  scheduleDraw(state);
}

/** The root selector, exported so tests and hosts do not duplicate the string. */
export const CROPPER_ROOT_SELECTOR = ROOT_SELECTOR;
