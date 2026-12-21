"use server";

import { revalidatePath } from "next/cache";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import { text } from "@/lib/forms";
import { visitRequestFromJson } from "@/lib/visit-form";

/** Server actions for Stage 6: the doctor's visit record. */

const area = (slug: string) => ({ kind: "hospital", slug }) as const;
const base = (slug: string) => `/api/v1/h/${encodeURIComponent(slug)}/me/doctor/appointments`;

async function attempt(work: () => Promise<FormState | void>): Promise<FormState> {
  try {
    return (await work()) ?? { ok: true };
  } catch (error) {
    if (error instanceof ApiError) return problemToFormState(error.problem);
    throw error;
  }
}

/** Saves the whole draft; with intent "sign", signs it after a successful save. */
export async function saveVisit(slug: string, appointmentId: string, _: FormState, form: FormData): Promise<FormState> {
  const sign = text(form, "intent") === "sign";
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/${appointmentId}/visit`, { method: "PUT", session: area(slug), body: visitRequestFromJson(text(form, "visit")) });
    if (sign) await apiFetch(`${base(slug)}/${appointmentId}/visit/sign`, { method: "POST", session: area(slug) });
    return { ok: true, data: { signed: sign ? "1" : "" } };
  });
  revalidatePath(`/${slug}/clinic/visits/${appointmentId}`);
  revalidatePath(`/${slug}/clinic`);
  return state;
}

export async function addAddendum(slug: string, appointmentId: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/${appointmentId}/visit/addenda`, { method: "POST", session: area(slug), body: { text: text(form, "text") } });
  });
  revalidatePath(`/${slug}/clinic/visits/${appointmentId}`);
  return state;
}
