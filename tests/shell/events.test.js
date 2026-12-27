import assert from "node:assert/strict";
import { afterEach, beforeEach, test } from "node:test";

const eventSources = [];
globalThis.EventSource = class {
  constructor(url) {
    this.url = url;
    this.isOpen = true;
    eventSources.push(this);
  }

  close() {
    this.isOpen = false;
  }
};
globalThis.document = new EventTarget();
const page = new EventTarget();
globalThis.dispatchEvent = e => page.dispatchEvent(e);
const { connect } = await import("../../src/EByte.Fily.Host/wwwroot/shell/events.js");

function setHidden(hidden) {
  document.hidden = hidden;
  document.dispatchEvent(new Event("visibilitychange"));
}

function openCount() {
  return eventSources.filter(e => e.isOpen).length;
}

beforeEach(() => {
  document.hidden = false;
});

afterEach(() => {
  setHidden(true);
  eventSources.length = 0;
});

test("passes events on to the page", () => {
  const received = [];
  page.addEventListener("fily:storage-changed", e => received.push(e.type));
  connect();
  eventSources[0].onmessage({ data: "storage-changed" });
  assert.equal(eventSources[0].url, "/api/events");
  assert.deepEqual(received, ["fily:storage-changed"]);
});

test("connects again after the connection ended, later each time it fails", t => {
  t.mock.timers.enable({ apis: ["setTimeout"] });
  t.mock.method(Math, "random", () => 0);
  connect();
  eventSources[0].onmessage({ data: "connected" });
  eventSources[0].onerror();
  assert.equal(openCount(), 0);
  t.mock.timers.tick(1000);
  assert.equal(openCount(), 1);

  eventSources[1].onerror();
  t.mock.timers.tick(1000);
  assert.equal(openCount(), 0);
  t.mock.timers.tick(1000);
  assert.equal(openCount(), 1);

  // Once it works again, the next retry is quick.
  eventSources[2].onmessage({ data: "connected" });
  eventSources[2].onerror();
  t.mock.timers.tick(1000);
  assert.equal(openCount(), 1);
});

test("is connected only while the tab is visible", t => {
  t.mock.timers.enable({ apis: ["setTimeout"] });
  connect();
  setHidden(true);
  assert.equal(openCount(), 0);
  setHidden(false);
  assert.equal(openCount(), 1);

  // A waiting retry must not connect a hidden tab.
  eventSources.at(-1).onerror();
  setHidden(true);
  t.mock.timers.tick(200_000);
  assert.equal(openCount(), 0);
});
