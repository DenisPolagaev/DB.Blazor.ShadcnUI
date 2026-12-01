// DB.Blazor.ShadcnUI — transport bridge for the MediaPlayer component.
//
// The browser already decodes and renders <audio>/<video>; this module only binds the native
// element, forwards the transport commands and reports play/pause, progress, end and error events.
// Progress is throttled because `timeupdate` can fire more often than a Blazor circuit needs.
//
// The module is idempotent: `bindMediaPlayer` unbinds any previous state first, and every helper
// treats an unbound root as a no-op. No global namespace, no dependency: an ES module.

const bindings = new WeakMap();

const MEDIA_SELECTOR = '[data-slot="media-player-video"], [data-slot="media-player-audio"]';

function clamp(value, min, max) {
  return Math.min(Math.max(value, min), max);
}

function mediaOf(root) {
  return root && typeof root.querySelector === "function"
    ? root.querySelector(MEDIA_SELECTOR)
    : null;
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

function reportProgress(state, force) {
  const media = state.media;
  if (!media) {
    return;
  }

  const now = typeof performance !== "undefined" ? performance.now() : Date.now();
  if (!force && now - state.lastReport < 200) {
    return;
  }
  state.lastReport = now;

  const duration = Number.isFinite(media.duration) && media.duration > 0 ? media.duration : 0;
  const current = Number.isFinite(media.currentTime) ? Math.max(0, media.currentTime) : 0;
  const fraction = duration > 0 ? clamp(current / duration, 0, 1) : 0;
  notify(state, "OnProgress", fraction, current, duration);
}

function errorMessage(error) {
  if (!error) {
    return "Playback error";
  }
  return error.message || `Playback error (code ${error.code ?? "unknown"})`;
}

/**
 * Binds one media player. Calling it twice re-binds from scratch.
 *
 * @param {Element} root the `data-slot="media-player"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `MediaPlayer` component.
 * @param {object} options the snapshotted component options.
 */
export function bindMediaPlayer(root, dotnet, options = {}) {
  if (!root || typeof root.querySelector !== "function") {
    return;
  }

  unbindMediaPlayer(root);

  const media = mediaOf(root);
  if (!media || typeof media.addEventListener !== "function") {
    return;
  }

  const state = {
    root,
    media,
    dotnet,
    options: {
      autoPlay: options.autoPlay === true,
      loop: options.loop === true,
      volume: Number.isFinite(options.volume) ? clamp(options.volume, 0, 1) : 1,
      muted: options.muted === true,
      playbackRate: Number.isFinite(options.playbackRate) && options.playbackRate > 0
        ? options.playbackRate
        : 1,
    },
    lastReport: 0,
    handlers: {},
  };

  state.handlers.onPlay = () => {
    root.dataset.state = "playing";
    notify(state, "OnPlayState", true);
    reportProgress(state, true);
  };
  state.handlers.onPause = () => {
    root.dataset.state = "paused";
    notify(state, "OnPlayState", false);
    reportProgress(state, true);
  };
  state.handlers.onEnded = () => {
    root.dataset.state = "ended";
    notify(state, "OnEnded");
  };
  state.handlers.onTimeUpdate = () => reportProgress(state, false);
  state.handlers.onMetadata = () => reportProgress(state, true);
  state.handlers.onError = () => {
    root.dataset.state = "error";
    root.dataset.error = "true";
    notify(state, "OnError", errorMessage(media.error));
  };
  state.handlers.onFullscreenChange = () => {
    const fullscreen = typeof document !== "undefined" && !!document.fullscreenElement;
    root.dataset.fullscreen = fullscreen ? "true" : "";
    notify(state, "OnFullscreen", fullscreen);
  };

  media.addEventListener("play", state.handlers.onPlay);
  media.addEventListener("pause", state.handlers.onPause);
  media.addEventListener("ended", state.handlers.onEnded);
  media.addEventListener("timeupdate", state.handlers.onTimeUpdate);
  media.addEventListener("durationchange", state.handlers.onMetadata);
  media.addEventListener("loadedmetadata", state.handlers.onMetadata);
  media.addEventListener("error", state.handlers.onError);

  if (typeof document !== "undefined" && typeof document.addEventListener === "function") {
    document.addEventListener("fullscreenchange", state.handlers.onFullscreenChange);
  }

  media.volume = state.options.volume;
  media.muted = state.options.muted;
  media.loop = state.options.loop;
  media.playbackRate = state.options.playbackRate;

  bindings.set(root, state);
  reportProgress(state, true);

  if (state.options.autoPlay) {
    const started = media.play();
    if (started && typeof started.catch === "function") {
      started.catch(() => {
        /* autoplay policy: the first explicit click will start playback */
      });
    }
  }
}

/** Removes every listener of a media player. Safe for an unbound element. */
export function unbindMediaPlayer(root) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const { media, handlers } = state;
  media.removeEventListener("play", handlers.onPlay);
  media.removeEventListener("pause", handlers.onPause);
  media.removeEventListener("ended", handlers.onEnded);
  media.removeEventListener("timeupdate", handlers.onTimeUpdate);
  media.removeEventListener("durationchange", handlers.onMetadata);
  media.removeEventListener("loadedmetadata", handlers.onMetadata);
  media.removeEventListener("error", handlers.onError);

  if (typeof document !== "undefined" && typeof document.removeEventListener === "function") {
    document.removeEventListener("fullscreenchange", handlers.onFullscreenChange);
  }

  bindings.delete(root);
}

/** Starts playback; returns whether the browser accepted the play() promise. */
export async function playMedia(root) {
  const state = stateOf(root);
  if (!state) {
    return false;
  }

  try {
    await state.media.play();
    return true;
  } catch (error) {
    state.root.dataset.state = "error";
    notify(state, "OnError", errorMessage(error));
    return false;
  }
}

/** Pauses playback. */
export function pauseMedia(root) {
  const state = stateOf(root);
  if (!state) {
    return false;
  }

  state.media.pause();
  return true;
}

/** Toggles playback; returns `true` while playing. */
export async function toggleMedia(root) {
  const state = stateOf(root);
  if (!state) {
    return false;
  }

  if (state.media.paused) {
    await playMedia(root);
    return !state.media.paused;
  }

  state.media.pause();
  return false;
}

/** Seeks to an absolute position in seconds. */
export function seekMedia(root, seconds) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const media = state.media;
  const duration = Number.isFinite(media.duration) && media.duration > 0 ? media.duration : null;
  const target = Math.max(0, Number(seconds) || 0);
  media.currentTime = duration === null ? target : Math.min(target, duration);
  reportProgress(state, true);
}

/** Sets the element volume in [0, 1]. */
export function setMediaVolume(root, volume) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.media.volume = clamp(Number(volume) || 0, 0, 1);
}

/** Sets the element mute state. */
export function setMediaMuted(root, muted) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  state.media.muted = muted === true;
}

/** Sets the playback rate. */
export function setPlaybackRate(root, rate) {
  const state = stateOf(root);
  if (!state) {
    return;
  }

  const value = Number(rate);
  state.media.playbackRate = Number.isFinite(value) && value > 0 ? value : 1;
}

/** Enters or leaves fullscreen; returns the resulting state. */
export async function toggleMediaFullscreen(root) {
  const state = stateOf(root);
  if (!state || typeof document === "undefined") {
    return false;
  }

  try {
    if (document.fullscreenElement) {
      await document.exitFullscreen();
      return false;
    }

    const target = typeof root.requestFullscreen === "function" ? root : state.media;
    if (target && typeof target.requestFullscreen === "function") {
      await target.requestFullscreen();
      return true;
    }
  } catch (error) {
    notify(state, "OnError", errorMessage(error));
  }

  return !!document.fullscreenElement;
}

/** A snapshot of the native element, used by tests and host code. */
export function getMediaState(root) {
  const state = stateOf(root);
  if (!state) {
    return null;
  }

  const media = state.media;
  return {
    paused: media.paused,
    ended: media.ended,
    currentTime: Number.isFinite(media.currentTime) ? media.currentTime : 0,
    duration: Number.isFinite(media.duration) ? media.duration : 0,
    volume: media.volume,
    muted: media.muted,
    playbackRate: media.playbackRate,
    fullscreen: typeof document !== "undefined" && !!document.fullscreenElement,
  };
}

/** The media selector, exported so tests and hosts do not duplicate the string. */
export const MEDIA_ELEMENT_SELECTOR = MEDIA_SELECTOR;
