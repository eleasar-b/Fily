// The part of window.fily that the public page of share links has; without sign-in there is no shell.

import { ApiError } from "./api-error.js";
import { request } from "./request.js";

window.fily = Object.freeze({ ApiError, request });
