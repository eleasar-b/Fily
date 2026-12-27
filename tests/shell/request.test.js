// Tests of the shell's request helper: node --test 'tests/shell/*.test.js'
import assert from "node:assert/strict";
import { beforeEach, test } from "node:test";
import { request } from "../../src/EByte.Fily.Host/wwwroot/shell/request.js";

let sent;
let reloads;

function answerWith(status, body) {
  globalThis.fetch = async (path, options) => {
    sent = { path, ...options };
    return new Response(body, { status });
  };
}

beforeEach(() => {
  reloads = 0;
  globalThis.location = { reload: () => reloads++ };
});

test("sends the body as JSON and returns the JSON of the answer", async () => {
  answerWith(200, '{"id":1}');
  assert.deepEqual(await request("/api/x", { method: "PUT", headers: new Headers({ "If-Match": "1" }), body: { name: "a" } }), { id: 1 });
  assert.equal(sent.body, '{"name":"a"}');
  assert.equal(sent.headers.get("Content-Type"), "application/json");
  assert.equal(sent.headers.get("If-Match"), "1");
});

test("returns null for an empty answer and for null", async () => {
  answerWith(204, null);
  assert.equal(await request("/api/x"), null);
  answerWith(200, "null");
  assert.equal(await request("/api/x"), null);
});

test("throws the Problem Details with the fields' sentences as the message", async () => {
  const errors = [{ field: "a", code: "x.a", detail: "First." }, { field: "b", code: "x.b", detail: "Second." }];
  answerWith(400, JSON.stringify({ code: "fily.invalid-input", detail: "Some values are not valid.", errors, traceId: "00-1" }));
  await assert.rejects(request("/api/x"), { name: "ApiError", status: 400, code: "fily.invalid-input", message: "First. Second.", errors, params: {}, traceId: "00-1" });
  assert.equal(reloads, 0);
});

test("throws an ApiError for the errors object of ASP.NET Core's ValidationProblem", async () => {
  answerWith(400, '{"title":"One or more validation errors occurred.","errors":{"Name":["Required"]}}');
  await assert.rejects(request("/api/x"), { name: "ApiError", status: 400, errors: [], message: "Fily could not do this (400)." });
});

test("throws without a code when a proxy answers", async () => {
  for (const status of [200, 502]) {
    answerWith(status, "<html></html>");
    await assert.rejects(request("/api/x"), { status, code: undefined, message: `Fily could not do this (${status}).` });
  }
});

test("reloads the page only when the session has ended", async () => {
  answerWith(401, '{"code":"fily.sign-in-required","detail":"Sign in to continue."}');
  await assert.rejects(request("/api/x"), { status: 401 });
  assert.equal(reloads, 1);
});

test("throws fily.offline without an answer, and the AbortError when aborted", async () => {
  globalThis.fetch = async () => { throw new TypeError("Failed to fetch"); };
  await assert.rejects(request("/api/x"), { status: null, code: "fily.offline" });
  globalThis.fetch = async (_, { signal }) => { throw signal.reason; };
  await assert.rejects(request("/api/x", { signal: AbortSignal.abort() }), { name: "AbortError" });
});
