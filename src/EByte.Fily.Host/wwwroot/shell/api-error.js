/** Why a request to Fily failed. Act on `code`; `message` is the English text to show. */
export class ApiError extends Error {
  /**
   * @param {number | null} status The HTTP status, or null if no answer came (code "fily.offline").
   * @param {object} [problem] The answer's Problem Details; a proxy's answer has none, and then no code.
   */
  constructor(status, problem) {
    // ASP.NET Core's own ValidationProblem has an object here instead of a list.
    const errors = Array.isArray(problem?.errors) ? problem.errors : [];
    super(errors.map(e => e.detail).join(" ") || problem?.detail
      || (status === null ? "Fily cannot be reached. Check your connection and try again." : `Fily could not do this (${status}).`));
    this.name = "ApiError";
    this.status = status;
    this.code = status === null ? "fily.offline" : problem?.code;
    this.params = problem?.params ?? {};
    /** What is wrong with which field: [{ field, code, detail, params }]. */
    this.errors = errors;
    this.traceId = problem?.traceId;
  }
}
