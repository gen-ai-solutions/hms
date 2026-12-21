/**
 * The API answers every failure with RFC 9457 problem details plus a `code`.
 * These helpers turn that into something a form can show.
 */

export type Problem = {
  status: number;
  code: string;
  title: string;
  detail?: string;
  /** Field errors, keyed by field name (camelCase), from validation failures. */
  errors?: Record<string, string[]>;
};

export class ApiError extends Error {
  constructor(public readonly problem: Problem) {
    super(problem.title);
    this.name = "ApiError";
  }

  get status() {
    return this.problem.status;
  }

  get code() {
    return this.problem.code;
  }
}

/** Builds a Problem from any response body, tolerating non-JSON or unexpected shapes. */
export function toProblem(status: number, body: unknown): Problem {
  const b = (typeof body === "object" && body !== null ? body : {}) as Record<string, unknown>;
  const errors =
    typeof b.errors === "object" && b.errors !== null
      ? Object.fromEntries(
          Object.entries(b.errors as Record<string, unknown>).map(([k, v]) => [
            k,
            Array.isArray(v) ? v.map(String) : [String(v)],
          ]),
        )
      : undefined;
  return {
    status,
    code: typeof b.code === "string" ? b.code : status === 0 ? "api_unreachable" : `http_${status}`,
    title: typeof b.title === "string" ? b.title : defaultTitle(status),
    detail: typeof b.detail === "string" ? b.detail : undefined,
    errors,
  };
}

function defaultTitle(status: number): string {
  if (status === 0) return "The service is not reachable right now. Please try again shortly.";
  if (status === 401) return "Please log in to continue.";
  if (status === 403) return "You do not have permission to do this.";
  if (status === 404) return "Not found.";
  if (status >= 500) return "Something went wrong on our side. Please try again.";
  return "The request could not be completed.";
}

/** State returned by every form's server action. */
export type FormState = {
  ok: boolean;
  message?: string;
  fieldErrors?: Record<string, string[]>;
  /** Values to show after success, such as a temporary password shown once. */
  data?: Record<string, string>;
};

export const initialFormState: FormState = { ok: false };

export function problemToFormState(problem: Problem): FormState {
  return { ok: false, message: problem.title, fieldErrors: problem.errors };
}
