// The connection on which the host tells this tab that something changed (GET /api/events). Every event
// goes out on window as "fily:<name>"; "fily:connected" means events may have been missed: load everything.

const minRetryDelay = 1000;
const maxRetryDelay = 60_000;
let eventSource = null;
let retryDelay = minRetryDelay;
let retryTimer;

function disconnect() {
  clearTimeout(retryTimer);
  eventSource?.close();
  eventSource = null;
}

/**
 * Connects, or disconnects while the tab is hidden: without HTTP/2 a browser allows six connections to
 * a site over all tabs, and a forgotten tab must not keep the session alive.
 */
export function connect() {
  disconnect();
  if (document.hidden) {
    return;
  }
  eventSource = new EventSource("/api/events");
  eventSource.onmessage = e => {
    retryDelay = minRetryDelay;
    dispatchEvent(new Event(`fily:${e.data}`));
  };
  // The browser connects again by itself only after some failures (not after a 503), so do it for all of
  // them; the random part keeps the tabs of a restarted pod from coming back all at once.
  eventSource.onerror = () => {
    disconnect();
    retryTimer = setTimeout(connect, retryDelay * (1 + Math.random()));
    retryDelay = Math.min(retryDelay * 2, maxRetryDelay);
  };
}

document.addEventListener("visibilitychange", connect);
