/*
 * DB.Blazor.ShadcnUI.Builder - the document bridge of the device preview.
 *
 * Device preview has to be an iframe: Tailwind breakpoints answer to the viewport, so a narrowed
 * <div> would still render the desktop layout. The studio posts the document into the frame, the
 * frame's <PagePreviewHost /> applies it and renders the real <PageRenderer />.
 *
 * The handshake is a heartbeat rather than a single "ready": the frame announces itself until the
 * first document arrives, and the studio answers every announcement, so neither side can lose the
 * first message to a load race.
 */

const MESSAGE = "shadcn-builder:document";
const READY = "shadcn-builder:ready";
const ANNOUNCE_INTERVAL = 400;
const ANNOUNCE_LIMIT = 10000;
const SEND_DEBOUNCE = 120;

const frames = new Set();
let pending = null;
let timer = 0;

export function send(json) {
    clearTimeout(timer);
    pending = json;

    timer = setTimeout(() => {
        const payload = { type: MESSAGE, json: pending };

        for (const frame of frames) {
            frame.postMessage(payload, window.location.origin);
        }

        pending = null;
    }, SEND_DEBOUNCE);
}

export function listen(dotNet) {
    const handler = (event) => {
        if (event.origin !== window.location.origin) {
            return;
        }

        if (!event.data || event.data.type !== READY || !event.source) {
            return;
        }

        frames.add(event.source);
        dotNet.invokeMethodAsync("SendPreviewDocument");
    };

    window.addEventListener("message", handler);

    return {
        dispose() {
            window.removeEventListener("message", handler);
            frames.clear();
            clearTimeout(timer);
        },
    };
}

export function connect(dotNet) {
    let received = false;

    const handler = (event) => {
        if (event.origin !== window.location.origin) {
            return;
        }

        const data = event.data;

        if (!data || data.type !== MESSAGE || typeof data.json !== "string") {
            return;
        }

        received = true;
        dotNet.invokeMethodAsync("Apply", data.json);
    };

    const announce = () => window.parent?.postMessage({ type: READY }, window.location.origin);

    window.addEventListener("message", handler);

    announce();

    const heartbeat = setInterval(() => {
        if (received) {
            clearInterval(heartbeat);
            return;
        }

        announce();
    }, ANNOUNCE_INTERVAL);

    setTimeout(() => clearInterval(heartbeat), ANNOUNCE_LIMIT);

    return {
        dispose() {
            clearInterval(heartbeat);
            window.removeEventListener("message", handler);
        },
    };
}
