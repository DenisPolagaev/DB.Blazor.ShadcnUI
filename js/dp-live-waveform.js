// DB.Blazor.ShadcnUI — microphone visualizer for the LiveWaveform component.
//
// `getUserMedia` and the AnalyserNode live in the browser; the canvas paints every frame locally and
// only the bar levels cross the interop boundary, at about 10 Hz. Stop closes every media track and
// the audio context, so the browser microphone indicator disappears immediately.
//
// Idle, unsupported and denied states are data attributes on the root, never exceptions. No global
// namespace, no dependency: an ES module.

const bindings = new WeakMap();

const CANVAS_SELECTOR = '[data-slot="live-waveform-canvas"]';
const SAMPLE_INTERVAL_MS = 100;

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function stateOf(root) {
  return root ? bindings.get(root) ?? null : null;
}

function notify(state, method, ...args) {
  const dotnet = state && state.dotnet;
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync(method, ...args);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function audioContextConstructor() {
  if (typeof window === "undefined") {
    return null;
  }
  return window.AudioContext || window.webkitAudioContext || null;
}

function isSupported() {
  return typeof navigator !== "undefined"
    && !!navigator.mediaDevices
    && typeof navigator.mediaDevices.getUserMedia === "function"
    && !!audioContextConstructor()
    && typeof window !== "undefined"
    && typeof window.requestAnimationFrame === "function";
}

function barColor(state) {
  if (typeof state.options.color === "string" && state.options.color.trim()) {
    return state.options.color;
  }

  if (typeof window !== "undefined" && typeof window.getComputedStyle === "function") {
    const color = window.getComputedStyle(state.canvas).color;
    if (color) {
      return color;
    }
  }

  return "#71717a";
}

function barCountOf(state) {
  const configured = Math.trunc(finite(state.options.barCount, 0));
  if (configured > 0) {
    return configured;
  }

  const step = Math.max(1, state.options.barWidth + state.options.barGap);
  return Math.max(8, Math.floor(state.width / step));
}

function resize(state) {
  const canvas = state.canvas;
  const rect = canvas.getBoundingClientRect();
  const width = Math.max(1, Math.round(rect.width || canvas.clientWidth || 1));
  const height = Math.max(1, Math.round(rect.height || canvas.clientHeight || 1));
  const ratio = typeof window !== "undefined" ? window.devicePixelRatio || 1 : 1;

  state.width = width;
  state.height = height;
  state.dpr = ratio;

  const pixelWidth = Math.max(1, Math.round(width * ratio));
  const pixelHeight = Math.max(1, Math.round(height * ratio));
  if (canvas.width !== pixelWidth || canvas.height !== pixelHeight) {
    canvas.width = pixelWidth;
    canvas.height = pixelHeight;
  }

  state.ctx.setTransform(ratio, 0, 0, ratio, 0, 0);
}

function drawBars(state, levels) {
  const context = state.ctx;
  if (!context) {
    return;
  }

  context.clearRect(0, 0, state.width, state.height);
  context.fillStyle = barColor(state);

  const count = Math.max(1, levels.length);
  const step = Math.max(1, state.options.barWidth + state.options.barGap);
  const center = state.height / 2;
  const minimum = Math.max(1, state.options.barHeight);

  for (let index = 0; index < count; index += 1) {
    const value = clamp(Number(levels[index]) || 0, 0, 1);
    const height = Math.max(minimum, value * state.height * 0.85);
    const x = index * step + state.options.barGap / 2;
    if (x > state.width) {
      break;
    }
    context.globalAlpha = levels.length === 0 ? 0.25 : 0.45 + value * 0.55;
    context.fillRect(x, center - height / 2, state.options.barWidth, height);
  }

  context.globalAlpha = 1;
}

function idleLevels(state) {
  return new Array(barCountOf(state)).fill(0.06);
}

function sample(state) {
  const analyser = state.analyser;
  if (!analyser) {
    return [];
  }

  if (!state.data || state.data.length !== analyser.frequencyBinCount) {
    state.data = new Uint8Array(analyser.frequencyBinCount);
  }

  analyser.getByteFrequencyData(state.data);
  const start = Math.floor(state.data.length * 0.05);
  const end = Math.max(start + 1, Math.floor(state.data.length * 0.4));
  const relevant = state.data.subarray(start, end);
  const count = barCountOf(state);
  const levels = new Array(count);

  for (let index = 0; index < count; index += 1) {
    const from = Math.floor((index / count) * relevant.length);
    const to = Math.max(from + 1, Math.floor(((index + 1) / count) * relevant.length));
    let sum = 0;
    for (let sampleIndex = from; sampleIndex < to && sampleIndex < relevant.length; sampleIndex += 1) {
      sum += relevant[sampleIndex];
    }
    const average = sum / Math.max(1, to - from) / 255;
    levels[index] = clamp(average, 0.02, 1);
  }

  return levels;
}

function tick(state) {
  if (!state.recording) {
    return;
  }

  state.raf = window.requestAnimationFrame(() => tick(state));
  const now = typeof performance !== "undefined" ? performance.now() : Date.now();
  if (now - state.lastSample < SAMPLE_INTERVAL_MS) {
    return;
  }
  state.lastSample = now;

  state.levels = sample(state);
  drawBars(state, state.levels);

  if (state.options.reportLevels) {
    notify(state, "OnLevels", state.levels.slice());
  }
}

function cleanupAudio(state) {
  if (state.stream) {
    for (const track of state.stream.getTracks()) {
      try {
        track.stop();
      } catch {
        /* an already-ended track is fine */
      }
    }
    state.stream = null;
  }

  if (state.audioContext && state.audioContext.state !== "closed") {
    try {
      const closing = state.audioContext.close();
      if (closing && typeof closing.catch === "function") {
        closing.catch(() => {});
      }
    } catch {
      /* a context that is already closing needs no help */
    }
  }

  state.audioContext = null;
  state.analyser = null;
  state.data = null;

  if (state.raf && typeof window !== "undefined") {
    window.cancelAnimationFrame(state.raf);
  }
  state.raf = 0;
}

function permissionMessage(error) {
  const name = error && error.name;
  if (name === "NotAllowedError" || name === "SecurityError") {
    return "Microphone permission was denied";
  }
  if (name === "NotFoundError" || name === "DevicesNotFoundError") {
    return "No microphone was found";
  }
  if (name === "NotReadableError" || name === "TrackStartError") {
    return "The microphone is already in use";
  }
  return (error && error.message) || "Microphone is not available";
}

/**
 * Binds one live waveform. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="live-waveform"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `LiveWaveform` component.
 * @param {object} options the snapshotted component options.
 */
export function bindLiveWaveform(root, dotnet, options = {}) {
  if (!root || typeof root.querySelector !== "function") {
    return;
  }

  unbindLiveWaveform(root);

  const canvas = root.querySelector(CANVAS_SELECTOR);
  const context = canvas && typeof canvas.getContext === "function" ? canvas.getContext("2d") : null;
  if (!canvas || !context) {
    return;
  }

  const supported = isSupported();
  const state = {
    root,
    canvas,
    ctx: context,
    dotnet,
    options: {
      color: typeof options.color === "string" && options.color.trim() ? options.color : null,
      barWidth: Math.max(1, finite(options.barWidth, 3)),
      barGap: Math.max(0, finite(options.barGap, 1)),
      barHeight: Math.max(1, finite(options.barHeight, 4)),
      barCount: Math.max(0, Math.trunc(finite(options.barCount, 0))),
      reportLevels: options.reportLevels === true,
    },
    supported,
    recording: false,
    stream: null,
    audioContext: null,
    analyser: null,
    data: null,
    levels: [],
    raf: 0,
    lastSample: 0,
    width: 1,
    height: 1,
    dpr: 1,
    resizeObserver: null,
  };

  resize(state);
  drawBars(state, idleLevels(state));

  root.dataset.supported = supported ? "true" : "false";
  if (!supported) {
    root.dataset.state = "unsupported";
  }

  notify(state, "OnSupport", supported);

  if (typeof ResizeObserver === "function") {
    state.resizeObserver = new ResizeObserver(() => {
      resize(state);
      if (!state.recording) {
        drawBars(state, idleLevels(state));
      }
    });
    state.resizeObserver.observe(root);
  } else if (typeof window !== "undefined" && typeof window.addEventListener === "function") {
    state.onWindowResize = () => {
      resize(state);
      if (!state.recording) {
        drawBars(state, idleLevels(state));
      }
    };
    window.addEventListener("resize", state.onWindowResize);
  }

  bindings.set(root, state);
}

/** Starts microphone capture; returns whether the stream was opened. */
export async function startLiveWaveform(root) {
  const state = stateOf(root);
  if (!state) {
    return false;
  }

  if (state.recording) {
    return true;
  }

  if (!state.supported) {
    root.dataset.state = "unsupported";
    notify(state, "OnError", "Live waveform is not supported in this browser");
    notify(state, "OnRecording", false);
    return false;
  }

  root.dataset.state = "starting";

  try {
    const constraints = {
      echoCancellation: true,
      noiseSuppression: true,
      autoGainControl: true,
    };
    if (state.options.deviceId) {
      constraints.deviceId = { exact: state.options.deviceId };
    }

    state.stream = await navigator.mediaDevices.getUserMedia({ audio: constraints });
    const AudioContextCtor = audioContextConstructor();
    if (!AudioContextCtor) {
      throw new Error("Live waveform is not supported in this browser");
    }

    const audioContext = new AudioContextCtor();
    const analyser = audioContext.createAnalyser();
    analyser.fftSize = 256;
    analyser.smoothingTimeConstant = 0.8;
    audioContext.createMediaStreamSource(state.stream).connect(analyser);

    state.audioContext = audioContext;
    state.analyser = analyser;

    if (typeof audioContext.resume === "function") {
      audioContext.resume().catch(() => {});
    }

    state.recording = true;
    state.levels = [];
    root.dataset.recording = "true";
    root.dataset.state = "recording";
    delete root.dataset.error;

    notify(state, "OnRecording", true);
    state.raf = window.requestAnimationFrame(() => tick(state));
    return true;
  } catch (error) {
    cleanupAudio(state);
    state.recording = false;
    delete root.dataset.recording;
    root.dataset.error = "true";
    root.dataset.state = (error && error.name === "NotAllowedError") ? "denied" : "error";
    notify(state, "OnError", permissionMessage(error));
    notify(state, "OnRecording", false);
    return false;
  }
}

/** Stops capture and releases every microphone track. */
export function stopLiveWaveform(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const wasRecording = state.recording;
  state.recording = false;
  cleanupAudio(state);

  root.dataset.state = state.supported ? "idle" : "unsupported";
  delete root.dataset.recording;

  drawBars(state, idleLevels(state));

  if (wasRecording) {
    notify(state, "OnRecording", false);
  }
}

/** Removes the resize observer and stops capture. Safe for an unbound element. */
export function unbindLiveWaveform(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  stopLiveWaveform(root);

  if (state.resizeObserver) {
    state.resizeObserver.disconnect();
  } else if (state.onWindowResize && typeof window !== "undefined") {
    window.removeEventListener("resize", state.onWindowResize);
  }

  delete root.dataset.supported;
  delete root.dataset.recording;
  delete root.dataset.error;
  bindings.delete(root);
}

/** The canvas selector, exported so tests and hosts do not duplicate the string. */
export const LIVEWAVEFORM_CANVAS_SELECTOR = CANVAS_SELECTOR;
