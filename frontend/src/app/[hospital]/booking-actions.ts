"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { PatientProfile, PatientPasswordReset } from "@/lib/api/types";
import { text } from "@/lib/forms";
import { patientProfileBody } from "@/lib/patient-form";

/** Server actions for Stage 4: booking by patients and by the front desk. */

const area = (slug: string) => ({ kind: "hospital", slug }) as const;
const base = (slug: string) => `/api/v1/h/${encodeURIComponent(slug)}`;

async function attempt(work: () => Promise<FormState | void>): Promise<FormState> {
  try {
    return (await work()) ?? { ok: true };
  } catch (error) {
    if (error instanceof ApiError) return problemToFormState(error.problem);
    throw error;
  }
}

function chosenSlot(form: FormData): FormState | string {
  const startsAt = text(form, "startsAt");
  return startsAt ?? { ok: false, message: "Choose a time.", fieldErrors: { startsAt: ["Choose a time."] } };
}

export async function bookAppointment(slug: string, doctorId: string, _: FormState, form: FormData): Promise<FormState> {
  const startsAt = chosenSlot(form);
  if (typeof startsAt !== "string") return startsAt;
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/me/appointments`, {
      method: "POST",
      session: area(slug),
      body: { patientId: text(form, "patientId"), doctorId, startsAt, reason: text(form, "reason") },
    });
  });
  if (!state.ok) return state;
  revalidatePath(`/${slug}/appointments`);
  redirect(`/${slug}/appointments?booked=1`);
}

export async function rescheduleMyAppointment(slug: string, appointmentId: string, _: FormState, form: FormData): Promise<FormState> {
  const startsAt = chosenSlot(form);
  if (typeof startsAt !== "string") return startsAt;
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/me/appointments/${appointmentId}/reschedule`, { method: "POST", session: area(slug), body: { startsAt } });
  });
  if (!state.ok) return state;
  revalidatePath(`/${slug}/appointments`);
  redirect(`/${slug}/appointments?moved=1`);
}

export async function cancelMyAppointment(slug: string, id: string, _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/me/appointments/${id}/cancel`, { method: "POST", session: area(slug), body: {} });
  });
  revalidatePath(`/${slug}/appointments`);
  return state;
}

// ----- Front desk -----

export async function deskCancel(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/desk/appointments/${id}/cancel`, { method: "POST", session: area(slug), body: { reason: text(form, "reason") ?? text(form, "note") } });
  });
  revalidatePath(`/${slug}/desk`);
  return state;
}

export async function deskReschedule(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const startsAt = chosenSlot(form);
  if (typeof startsAt !== "string") return startsAt;
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/desk/appointments/${id}/reschedule`, { method: "POST", session: area(slug), body: { startsAt } });
  });
  if (!state.ok) return state;
  revalidatePath(`/${slug}/desk`);
  redirect(`/${slug}/desk`);
}

export async function deskBook(slug: string, patientId: string, doctorId: string, _: FormState, form: FormData): Promise<FormState> {
  const startsAt = chosenSlot(form);
  if (typeof startsAt !== "string") return startsAt;
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/desk/appointments`, {
      method: "POST",
      session: area(slug),
      body: { patientId, doctorId, startsAt, reason: text(form, "reason") },
    });
  });
  if (!state.ok) return state;
  revalidatePath(`/${slug}/desk`);
  redirect(`/${slug}/desk/patients/${patientId}?booked=1`);
}

export async function deskRegisterPatient(slug: string, _: FormState, form: FormData): Promise<FormState> {
  let created: PatientProfile | null = null;
  const state = await attempt(async () => {
    created = await apiFetch<PatientProfile>(`${base(slug)}/desk/patients`, {
      method: "POST",
      session: area(slug),
      body: {
        fullName: text(form, "fullName") ?? "",
        phone: text(form, "phone") ?? "",
        dateOfBirth: text(form, "dateOfBirth"),
        sex: text(form, "sex"),
        email: text(form, "email"),
      },
    });
  });
  if (!state.ok || !created) return state;
  redirect(`/${slug}/desk/patients/${(created as PatientProfile).id}`);
}

export async function deskResetPatientPassword(slug: string, id: string, _: FormState): Promise<FormState> {
  return attempt(async () => {
    const result = await apiFetch<PatientPasswordReset>(`${base(slug)}/desk/patients/${id}/reset-password`, { method: "POST", session: area(slug) });
    return { ok: true, data: { name: "", temporaryPassword: result.temporaryPassword } };
  });
}

/** The desk gives a patient it registered an online login, with a temporary password shown once. */
export async function deskGiveOnlineAccess(slug: string, id: string, _: FormState): Promise<FormState> {
  // No revalidation here: the page would re-render without this card and lose the password before it is read.
  return attempt(async () => {
    const result = await apiFetch<PatientPasswordReset>(`${base(slug)}/desk/patients/${id}/online-access`, { method: "POST", session: area(slug) });
    return { ok: true, data: { name: "", temporaryPassword: result.temporaryPassword } };
  });
}

/** The desk edits a patient's details with the same form patients use. */
export async function deskUpdatePatient(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/desk/patients/${id}`, { method: "PUT", session: area(slug), body: patientProfileBody(form) });
  });
  revalidatePath(`/${slug}/desk/patients/${id}`);
  return state;
}
