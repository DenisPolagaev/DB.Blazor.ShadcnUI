// DB.Blazor.ShadcnUI — the Confetti particle engine.
//
// Magic UI wraps `canvas-confetti`; shipping a third-party runtime is out of scope for this library,
// so the module reproduces the observable behaviour on the same surface: one full-size canvas, a
// burst of `particleCount` particles from a normalized `origin`, `spread` in degrees, gravity,
// drag, rotation and the three canvas-confetti shapes (square, circle, star).
//
// Particles are seeded, so the same options render the same burst instead of depending on
// Math.random. The loop stops, clears the canvas and calls `OnConfettiCompleted` on the .NET
// component. `prefers-reduced-motion: reduce` skips the animation and completes immediately.
//
// No global namespace, no dependency: an ES module.

const bindings = new WeakMap();

const DEFAULT_COLORS = ["#a864fd", "#29cdff", "#78ff44", "#ff718d", "#fdff6a"];
const DEFAULT_SHAPES = ["square", "circle", "star"];
const START_VELOCITY_SCALE = 9;
const GRAVITY_SCALE = 900;
const MAX_DEVICE_PIXEL_RATIO = 2;

function finite(value, fallback) {
  const number = Number(value);
  return Number.isFinite(number) ? number : fallback;
}

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function mulberry32(seed) {
  let state = seed | 0;
  return () => {
    state = (state + 0x6d2b79f5) | 0;
    let value = Math.imul(state ^ (state >>> 15), 1 | state);
    value = (value + Math.imul(value ^ (value >>> 7), 61 | value)) ^ value;
    return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
  };
}

function reducedMotion() {
  return typeof window !== "undefined"
    && typeof window.matchMedia === "function"
    && window.matchMedia("(prefers-reduced-motion: reduce)").matches;
}

function canvasSize(canvas) {
  const rect = canvas.getBoundingClientRect();
  const width = Math.max(1, Math.round(rect.width || canvas.clientWidth || 300));
  const height = Math.max(1, Math.round(rect.height || canvas.clientHeight || 150));
  return { width, height };
}

function resize(state) {
  const { canvas, ctx } = state;
  const { width, height } = canvasSize(canvas);
  const dpr = Math.min(window.devicePixelRatio || 1, MAX_DEVICE_PIXEL_RATIO);
  state.width = width;
  state.height = height;
  state.dpr = dpr;
  canvas.width = Math.max(1, Math.round(width * dpr));
  canvas.height = Math.max(1, Math.round(height * dpr));
  ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  ctx.clearRect(0, 0, width, height);
}

function createState(canvas) {
  const context = canvas.getContext("2d");
  const state = {
    canvas,
    ctx: context,
    width: 0,
    height: 0,
    dpr: 1,
    particles: [],
    frame: 0,
    runId: 0,
    dotnet: null,
    observer: null,
  };

  if (typeof ResizeObserver === "function") {
    state.observer = new ResizeObserver(() => {
      if (!state.frame) {
        return;
      }
      resize(state);
    });
    state.observer.observe(canvas);
  }

  return state;
}

function ensure(canvas) {
  let state = bindings.get(canvas);
  if (!state) {
    state = createState(canvas);
    bindings.set(canvas, state);
  }
  return state;
}

function stop(state) {
  state.runId += 1;
  if (state.frame) {
    cancelAnimationFrame(state.frame);
    state.frame = 0;
  }
  if (state.ctx) {
    state.ctx.clearRect(0, 0, state.width, state.height);
  }
  state.particles = [];
}

function notifyCompletion(state, run) {
  state.canvas.setAttribute("data-state", "idle");
  const dotnet = state.dotnet;
  if (!dotnet || typeof dotnet.invokeMethodAsync !== "function") {
    return;
  }

  try {
    const result = dotnet.invokeMethodAsync("OnConfettiCompleted", run);
    if (result && typeof result.catch === "function") {
      result.catch(() => {});
    }
  } catch {
    /* a disconnected circuit must not break the page */
  }
}

function resolveOptions(options, run) {
  const colors = Array.isArray(options.colors) && options.colors.length > 0
    ? options.colors.filter((color) => typeof color === "string" && color.length > 0)
    : DEFAULT_COLORS;
  const shapes = Array.isArray(options.shapes) && options.shapes.length > 0
    ? options.shapes
    : DEFAULT_SHAPES;

  return {
    count: Math.trunc(clamp(finite(options.particleCount, 50), 1, 1000)),
    spread: clamp(finite(options.spread, 45), 0, 360),
    startVelocity: finite(options.startVelocity, 45),
    gravity: finite(options.gravity, 1),
    drift: finite(options.drift, 0),
    scalar: clamp(finite(options.scalar, 1), 0.1, 5),
    originX: clamp(finite(options.originX, 0.5), 0, 1),
    originY: clamp(finite(options.originY, 0.5), 0, 1),
    duration: clamp(finite(options.duration, 3), 0.2, 30),
    colors: colors.length > 0 ? colors : DEFAULT_COLORS,
    shapes: shapes.length > 0 ? shapes : DEFAULT_SHAPES,
    random: mulberry32((finite(options.seed, 1337) | 0) + (run * 7919)),
  };
}

function spawn(options, state) {
  const particles = [];
  const originX = options.originX * state.width;
  const originY = options.originY * state.height;
  const halfSpread = (options.spread * Math.PI) / 360;

  for (let index = 0; index < options.count; index++) {
    const angle = (-Math.PI / 2) + ((options.random() - 0.5) * 2 * halfSpread);
    const speed = Math.max(40, options.startVelocity * START_VELOCITY_SCALE)
      * (0.55 + (options.random() * 0.45));
    const color = options.colors[Math.floor(options.random() * options.colors.length)];
    const shape = options.shapes[Math.floor(options.random() * options.shapes.length)];
    const size = (5 + (options.random() * 7)) * options.scalar;

    particles.push({
      x: originX,
      y: originY,
      vx: Math.cos(angle) * speed + (options.drift * 12),
      vy: Math.sin(angle) * speed,
      size,
      color,
      shape,
      rotation: options.random() * Math.PI * 2,
      spin: (options.random() - 0.5) * 14,
      drag: 0.999 ** (1 + (options.random() * 0.6)),
      ttl: options.duration * (0.65 + (options.random() * 0.35)),
      gravity: options.gravity,
    });
  }

  return particles;
}

function drawStar(ctx, radius) {
  const inner = radius * 0.45;
  ctx.beginPath();
  for (let point = 0; point < 10; point++) {
    const distance = point % 2 === 0 ? radius : inner;
    const angle = (Math.PI / 5) * point - Math.PI / 2;
    const x = Math.cos(angle) * distance;
    const y = Math.sin(angle) * distance;
    if (point === 0) {
      ctx.moveTo(x, y);
    } else {
      ctx.lineTo(x, y);
    }
  }
  ctx.closePath();
  ctx.fill();
}

function draw(ctx, particle) {
  const alpha = clamp(particle.ttl / 0.5, 0, 1);
  ctx.save();
  ctx.globalAlpha = alpha;
  ctx.fillStyle = particle.color;
  ctx.translate(particle.x, particle.y);
  ctx.rotate(particle.rotation);

  if (particle.shape === "circle") {
    ctx.beginPath();
    ctx.arc(0, 0, particle.size / 2, 0, Math.PI * 2);
    ctx.fill();
  } else if (particle.shape === "star") {
    drawStar(ctx, particle.size);
  } else {
    ctx.fillRect(-particle.size / 2, -particle.size / 2, particle.size, particle.size);
  }

  ctx.restore();
}

/**
 * Binds the .NET callback of a confetti canvas. Calling it again only replaces the callback.
 *
 * @param {HTMLCanvasElement} canvas The `[data-slot='confetti-canvas']` element.
 * @param {object} dotnet The DotNetObjectReference of the component.
 */
export function bindConfetti(canvas, dotnet) {
  if (!canvas) {
    return;
  }
  ensure(canvas).dotnet = dotnet ?? null;
}

/**
 * Fires one burst. Options mirror the canvas-confetti names: particleCount, spread,
 * startVelocity, gravity, drift, scalar, originX/originY, colors, shapes, duration, seed.
 *
 * @param {HTMLCanvasElement} canvas The `[data-slot='confetti-canvas']` element.
 * @param {object} options The normalized burst options.
 */
export function fireConfetti(canvas, options = {}) {
  if (!canvas) {
    return;
  }

  const state = ensure(canvas);
  if (!state.ctx) {
    return;
  }

  stop(state);
  const run = state.runId;
  resize(state);

  if (reducedMotion()) {
    notifyCompletion(state, run);
    return;
  }

  const normalized = resolveOptions(options, run);
  state.particles = spawn(normalized, state);
  state.canvas.setAttribute("data-state", "firing");

  const total = normalized.duration * 1000;
  let previous = 0;

  const step = (now) => {
    if (state.runId !== run) {
      return;
    }

    if (!previous) {
      previous = now;
    }

    const dt = clamp((now - previous) / 1000, 0, 0.05);
    previous = now;
    state.ctx.clearRect(0, 0, state.width, state.height);

    const alive = [];
    for (const particle of state.particles) {
      particle.vy += particle.gravity * GRAVITY_SCALE * dt;
      const drag = Math.pow(particle.drag, dt * 60);
      particle.vx *= drag;
      particle.vy *= drag;
      particle.x += particle.vx * dt;
      particle.y += particle.vy * dt;
      particle.rotation += particle.spin * dt;
      particle.ttl -= dt;

      if (particle.ttl > 0
        && particle.y < state.height + 60
        && particle.x > -60
        && particle.x < state.width + 60) {
        alive.push(particle);
        draw(state.ctx, particle);
      }
    }

    state.particles = alive;
    const elapsed = now - (state.start ?? now);
    if (!state.start) {
      state.start = now;
    }

    if (alive.length === 0 || elapsed >= total) {
      state.frame = 0;
      state.start = 0;
      state.ctx.clearRect(0, 0, state.width, state.height);
      state.particles = [];
      notifyCompletion(state, run);
      return;
    }

    state.frame = requestAnimationFrame(step);
  };

  state.start = 0;
  state.frame = requestAnimationFrame(step);
}

/**
 * Stops the loop and clears the canvas without notifying .NET.
 *
 * @param {HTMLCanvasElement} canvas The confetti canvas.
 */
export function resetConfetti(canvas) {
  const state = canvas ? bindings.get(canvas) : null;
  if (state) {
    stop(state);
  }
}

/**
 * Stops the loop, clears the canvas and drops every binding; safe for an unbound canvas.
 *
 * @param {HTMLCanvasElement} canvas The confetti canvas.
 */
export function disposeConfetti(canvas) {
  const state = canvas ? bindings.get(canvas) : null;
  if (!state) {
    return;
  }

  stop(state);
  state.observer?.disconnect();
  state.observer = null;
  bindings.delete(canvas);
}
