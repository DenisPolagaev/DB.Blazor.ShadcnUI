/*
 * Typeset designer keyboard bridge. The designer's shortcuts must work while the user is reading
 * the preview iframe, so the preview document forwards the keys it receives to the host page
 * (upstream does the same with postMessage) and the host dispatches them to .NET.
 */

const COMMAND_TYPE = 'typeset-command';
const COMMANDS = new Set(['shuffle', 'reset', 'undo', 'redo', 'toggle-theme']);

function isEditable(target) {
  const tag = target?.tagName;
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || target?.isContentEditable === true;
}

let keyHandler = null;

/** Installs the preview-side key forwarder. Call it from the preview page. */
export function forwardKeys() {
  if (keyHandler) {
    document.removeEventListener('keydown', keyHandler);
  }

  keyHandler = (event) => {
    if (event.defaultPrevented || isEditable(event.target)) {
      return;
    }

    const key = event.key;
    let command = null;

    if ((event.metaKey || event.ctrlKey) && key.toLowerCase() === 'z') {
      command = event.shiftKey ? 'redo' : 'undo';
    } else if (!event.metaKey && !event.ctrlKey && !event.altKey) {
      if (key === 'r') {
        command = 'shuffle';
      } else if (key === 'R') {
        command = 'reset';
      } else if (key === 'd' || key === 'D') {
        command = 'toggle-theme';
      }
    }

    if (!command) {
      return;
    }

    event.preventDefault();
    parent.postMessage({ type: COMMAND_TYPE, command }, location.origin);
  };

  document.addEventListener('keydown', keyHandler);
}

/** Installs the host-side message listener that dispatches to the designer. */
export function listenCommands(dotNet) {
  window.addEventListener('message', (event) => {
    if (event.origin !== location.origin || !event.data || event.data.type !== COMMAND_TYPE) {
      return;
    }

    const command = String(event.data.command ?? '');
    if (COMMANDS.has(command)) {
      dotNet.invokeMethodAsync('HandleTypesetCommand', command);
    }
  });
}

/** Applies the designer theme to the host document (the preview carries its own `dark` flag). */
export function setHostTheme(dark) {
  document.documentElement.classList.toggle('dark', dark);
  try {
    localStorage.setItem('dp-dark', dark ? '1' : '0');
  } catch {
    // storage disabled
  }
}
