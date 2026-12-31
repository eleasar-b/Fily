import { ApiError } from "./api-error.js";

/**
 * Calls Fily's API and returns the JSON of the answer, or null if it is empty.
 * @param {string} path The full path, such as "/api/ebyte.fily.files/recent".
 * @param {RequestInit} [options] As for fetch, but `body` is a value that is sent as JSON.
 * @throws {ApiError} When the request fails; an aborted one throws the AbortError of fetch.
 */
export async function request(path, { body, ...options } = {}) {
  if (body !== undefined) {
    options.body = JSON.stringify(body);
    options.headers = new Headers(options.headers);
    options.headers.set("Content-Type", "application/json");
  }
  let response;
  let text;
  try {
    response = await fetch(path, options);
    text = await response.text();
  } catch (error) {
    throw options.signal?.aborted ? error : new ApiError(null);
  }
  const json = parse(text);
  if (response.ok && json !== undefined) {
    return json;
  }
  const apiError = new ApiError(response.status, json);
  if (apiError.code === "fily.sign-in-required") {
    // The session ended; reloading sends the browser through sign-in and back here.
    location.reload();
  }
  throw apiError;
}

// Undefined for something else than JSON, such as a proxy's HTML page.
function parse(text) {
  try {
    return text === "" ? null : JSON.parse(text);
  } catch {
    return undefined;
  }
}
