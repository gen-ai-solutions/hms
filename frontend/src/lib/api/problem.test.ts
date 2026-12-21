import { describe, expect, it } from "vitest";
import { ApiError, problemToFormState, toProblem } from "./problem";

describe("toProblem", () => {
  it("reads code, title and field errors from a validation problem", () => {
    const problem = toProblem(400, {
      code: "validation_failed",
      title: "One or more fields are invalid.",
      errors: { slug: ["Too short."], name: "Required." },
    });

    expect(problem).toEqual({
      status: 400,
      code: "validation_failed",
      title: "One or more fields are invalid.",
      detail: undefined,
      errors: { slug: ["Too short."], name: ["Required."] },
    });
  });

  it("falls back to safe defaults for bodies that are not problem details", () => {
    expect(toProblem(502, "<html>Bad gateway</html>")).toMatchObject({ code: "http_502", title: expect.stringContaining("our side") });
    expect(toProblem(0, null)).toMatchObject({ code: "api_unreachable" });
    expect(toProblem(401, null).title).toMatch(/log in/i);
  });

  it("converts to form state for display", () => {
    const state = problemToFormState(toProblem(409, { code: "slug_taken", title: "Taken." }));
    expect(state).toEqual({ ok: false, message: "Taken.", fieldErrors: undefined });
  });

  it("wraps problems in an error with status and code", () => {
    const error = new ApiError(toProblem(403, { code: "hospital_paused", title: "Paused." }));
    expect(error.status).toBe(403);
    expect(error.code).toBe("hospital_paused");
    expect(error.message).toBe("Paused.");
  });
});
