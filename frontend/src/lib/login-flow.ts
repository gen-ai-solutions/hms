import "server-only";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { SessionArea } from "@/lib/api/cookies";
import type { Me, TwoStepChallenge } from "@/lib/api/types";
import { raw, text } from "@/lib/forms";

/**
 * One login form, two steps. Without a challenge in the form it checks the phone number and
 * password; with one it sends the authenticator code. A challenge comes back to the form as
 * data (never in the address bar), and is kept after a wrong code so the person can try again.
 */
export async function submitLogin(path: string, area: SessionArea, form: FormData): Promise<{ state: FormState; me: Me | null }> {
  const challenge = raw(form, "challenge");
  try {
    if (challenge) {
      const me = await apiFetch<Me>(`${path}/login/two-step`, {
        method: "POST",
        body: { challenge, code: text(form, "code") ?? "" },
        storeSession: area,
      });
      return { state: { ok: true }, me };
    }

    const result = await apiFetch<Me | TwoStepChallenge>(`${path}/login`, {
      method: "POST",
      body: { phone: text(form, "phone") ?? "", password: raw(form, "password") },
      storeSession: area,
    });
    if ("twoStepRequired" in result) {
      return { state: { ok: false, data: { challenge: result.challenge } }, me: null };
    }

    return { state: { ok: true }, me: result };
  } catch (error) {
    if (!(error instanceof ApiError)) throw error;
    const state = problemToFormState(error.problem);
    // A wrong code keeps the second step open; an expired challenge starts again.
    const keep = challenge && error.problem.code !== "two_step_expired" && error.problem.code !== "locked_out";
    return { state: keep ? { ...state, data: { challenge } } : state, me: null };
  }
}
