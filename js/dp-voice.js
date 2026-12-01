// DB.Blazor.ShadcnUI — Web Speech bridge for the VoiceInput and VoicePicker components.
//
// SpeechRecognition (with the webkit prefix), enumerateDevices and speechSynthesis all live in the
// browser. This module normalizes their support matrix, forwards final/interim transcripts and the
// listening state, lists microphones and voices, and speaks the VoicePicker preview. Unsupported
// APIs are reported as a state, never an exception. No global namespace, no dependency: an ES module.

const voiceInputBindings = new WeakMap();
const voicePickerBindings = new WeakMap();

function notify(dotnet, method, ...args) {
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

function recognitionConstructor() {
  if (typeof window === "undefined") {
    return null;
  }
  return window.SpeechRecognition || window.webkitSpeechRecognition || null;
}

function synthesisOf() {
  return typeof window !== "undefined" && window.speechSynthesis
    ? window.speechSynthesis
    : null;
}

/** The browser support matrix consumed by `VoiceInput` and `VoicePicker`. */
export function getVoiceSupport() {
  return {
    speechRecognition: !!recognitionConstructor(),
    speechSynthesis: !!synthesisOf() && typeof window.SpeechSynthesisUtterance === "function",
    mediaDevices: typeof navigator !== "undefined"
      && !!navigator.mediaDevices
      && typeof navigator.mediaDevices.enumerateDevices === "function",
  };
}

/**
 * Lists the audio input devices. Labels are empty until the browser grants the microphone
 * permission; the caller still receives the device ids.
 */
export async function listMicrophones() {
  if (typeof navigator === "undefined"
    || !navigator.mediaDevices
    || typeof navigator.mediaDevices.enumerateDevices !== "function") {
    return [];
  }

  try {
    const devices = await navigator.mediaDevices.enumerateDevices();
    return devices
      .filter((device) => device.kind === "audioinput")
      .map((device, index) => ({
        deviceId: device.deviceId || `microphone-${index}`,
        label: device.label || "",
      }));
  } catch {
    return [];
  }
}

/** The browser speech-synthesis voices, in the `VoiceOption` shape. */
export function listSpeechVoices() {
  const synthesis = synthesisOf();
  if (!synthesis || typeof synthesis.getVoices !== "function") {
    return [];
  }

  return synthesis.getVoices().map((voice) => ({
    id: voice.voiceURI || voice.name,
    name: voice.name,
    lang: voice.lang || null,
    localService: voice.localService === true,
    default: voice.default === true,
  }));
}

/**
 * Speaks a preview with the named voice.
 *
 * @param {string} voiceName the voice to use.
 * @param {string|null} text the text to speak; a short built-in sample when omitted.
 * @param {string|null} lang the BCP-47 language tag of the voice.
 * @returns {boolean} whether the preview was queued.
 */
export function speakVoicePreview(voiceName, text, lang) {
  const synthesis = synthesisOf();
  if (!synthesis || typeof window === "undefined" || typeof window.SpeechSynthesisUtterance !== "function") {
    return false;
  }

  try {
    synthesis.cancel();
    const sample = typeof text === "string" && text.trim()
      ? text
      : `Hello, this is a preview of ${voiceName || "this voice"}.`;
    const utterance = new window.SpeechSynthesisUtterance(sample);

    if (typeof lang === "string" && lang) {
      utterance.lang = lang;
    }

    const voices = typeof synthesis.getVoices === "function" ? synthesis.getVoices() : [];
    const match = voices.find((voice) => voice.name === voiceName)
      || (lang ? voices.find((voice) => voice.lang === lang) : undefined);
    if (match) {
      utterance.voice = match;
    }

    synthesis.speak(utterance);
    return true;
  } catch {
    return false;
  }
}

/** Stops any voice preview that is still speaking. */
export function stopVoicePreview() {
  const synthesis = synthesisOf();
  if (synthesis) {
    try {
      synthesis.cancel();
    } catch {
      /* a stopped synthesis has nothing left to cancel */
    }
  }
}

/**
 * Binds the `voiceschanged` listener of a VoicePicker: Chromium fills the voice list
 * asynchronously, so the first `getVoices()` call may be empty.
 *
 * @param {Element} root the `data-slot="voice-picker"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `VoicePicker` component.
 */
export function bindVoicePicker(root, dotnet) {
  if (!root) {
    return;
  }

  unbindVoicePicker(root);
  const synthesis = synthesisOf();
  const state = { root, dotnet, synthesis, handler: null };

  if (synthesis && typeof synthesis.addEventListener === "function") {
    state.handler = () => notify(dotnet, "OnVoicesChanged");
    synthesis.addEventListener("voiceschanged", state.handler);
  }

  voicePickerBindings.set(root, state);
}

/** Removes the `voiceschanged` listener. Safe for an unbound element. */
export function unbindVoicePicker(root) {
  const state = root ? voicePickerBindings.get(root) : null;
  if (!state) {
    return;
  }

  if (state.synthesis && state.handler && typeof state.synthesis.removeEventListener === "function") {
    state.synthesis.removeEventListener("voiceschanged", state.handler);
  }

  voicePickerBindings.delete(root);
}

/**
 * Binds one VoiceInput. Calling it twice re-binds from scratch; an active recognition session is
 * stopped first so the old callbacks cannot keep writing into a replaced component.
 *
 * @param {Element} root the `data-slot="voice-input"` element.
 * @param {object} dotnet the `DotNetObjectReference` of the `VoiceInput` component.
 * @param {object} options the snapshotted component options.
 */
export function bindVoiceInput(root, dotnet, options = {}) {
  if (!root) {
    return;
  }

  unbindVoiceInput(root);

  const state = {
    root,
    dotnet,
    options: {
      language: typeof options.language === "string" && options.language ? options.language : null,
      continuous: options.continuous === true,
      interimResults: options.interimResults === true,
      deviceId: typeof options.deviceId === "string" && options.deviceId ? options.deviceId : null,
    },
    recognition: null,
    listening: false,
    stopRequested: false,
    disposed: false,
  };

  root.dataset.supported = recognitionConstructor() ? "true" : "false";
  if (!recognitionConstructor()) {
    root.dataset.unsupported = "true";
  }

  voiceInputBindings.set(root, state);
}

/** Starts speech recognition; returns whether a session was opened. */
export function startVoiceInput(root) {
  const state = root ? voiceInputBindings.get(root) : null;
  if (!state) {
    return false;
  }

  if (state.listening) {
    return true;
  }

  const Recognition = recognitionConstructor();
  if (!Recognition) {
    state.root.dataset.supported = "false";
    state.root.dataset.unsupported = "true";
    state.root.dataset.state = "unsupported";
    notify(state.dotnet, "OnError", "Speech recognition is not supported in this browser");
    return false;
  }

  state.stopRequested = false;

  try {
    const recognition = new Recognition();
    if (state.options.language) {
      recognition.lang = state.options.language;
    }
    recognition.continuous = state.options.continuous;
    recognition.interimResults = state.options.interimResults;
    recognition.maxAlternatives = 1;

    recognition.onstart = () => {
      if (state.disposed) {
        return;
      }
      state.listening = true;
      state.root.dataset.listening = "true";
      state.root.dataset.state = "listening";
      delete state.root.dataset.error;
      notify(state.dotnet, "OnListening", true);
    };

    recognition.onresult = (event) => {
      if (state.disposed || !event || !event.results) {
        return;
      }

      let finalText = "";
      let interimText = "";
      for (let index = event.resultIndex; index < event.results.length; index += 1) {
        const result = event.results[index];
        const transcript = result && result[0] ? result[0].transcript : "";
        if (!transcript) {
          continue;
        }
        if (result.isFinal) {
          finalText += transcript;
        } else {
          interimText += transcript;
        }
      }

      if (finalText) {
        notify(state.dotnet, "OnTranscript", finalText, true);
      }
      if (interimText) {
        notify(state.dotnet, "OnTranscript", interimText, false);
      }
    };

    recognition.onerror = (event) => {
      if (state.disposed) {
        return;
      }

      state.listening = false;
      delete state.root.dataset.listening;
      state.root.dataset.error = "true";
      state.root.dataset.state = "error";
      notify(state.dotnet, "OnError", recognitionErrorMessage(event && event.error));
    };

    recognition.onend = () => {
      if (state.disposed) {
        return;
      }

      state.listening = false;
      delete state.root.dataset.listening;
      if (state.root.dataset.state === "listening") {
        state.root.dataset.state = "idle";
      }
      notify(state.dotnet, "OnListening", false);
    };

    state.recognition = recognition;
    recognition.start();
    state.listening = true;
    state.root.dataset.listening = "true";
    state.root.dataset.state = "listening";
    notify(state.dotnet, "OnListening", true);
    return true;
  } catch (error) {
    state.listening = false;
    state.root.dataset.error = "true";
    state.root.dataset.state = "error";
    notify(state.dotnet, "OnError", recognitionErrorMessage(error && error.error, error && error.message));
    return false;
  }
}

/** Stops speech recognition. */
export function stopVoiceInput(root) {
  const state = root ? voiceInputBindings.get(root) : null;
  if (!state) {
    return false;
  }

  state.stopRequested = true;
  if (state.recognition) {
    try {
      state.recognition.stop();
    } catch {
      /* a session that already ended needs no stop */
    }
  }

  state.listening = false;
  delete state.root.dataset.listening;
  if (state.root.dataset.state === "listening") {
    state.root.dataset.state = "idle";
  }
  return true;
}

/** Selects the microphone the next recognition session should prefer. */
export function setVoiceInputDevice(root, deviceId) {
  const state = root ? voiceInputBindings.get(root) : null;
  if (!state) {
    return;
  }

  state.options.deviceId = typeof deviceId === "string" && deviceId ? deviceId : null;
}

/** Detaches every handler and stops an in-flight session. Safe for an unbound element. */
export function unbindVoiceInput(root) {
  const state = root ? voiceInputBindings.get(root) : null;
  if (!state) {
    return;
  }

  state.disposed = true;
  if (state.recognition) {
    try {
      state.recognition.abort();
    } catch {
      /* an already-ended session has nothing to abort */
    }
  }

  delete state.root.dataset.listening;
  voiceInputBindings.delete(root);
}

function recognitionErrorMessage(code, message) {
  switch (code) {
    case "not-allowed":
    case "service-not-allowed":
      return "Microphone permission was denied";
    case "audio-capture":
      return "No microphone was found";
    case "no-speech":
      return "No speech was detected";
    case "network":
      return "The speech service is unreachable";
    case "aborted":
      return "Speech recognition was aborted";
    default:
      return message || "Speech recognition failed";
  }
}
