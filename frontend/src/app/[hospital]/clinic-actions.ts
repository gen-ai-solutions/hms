"use server";

import { revalidatePath } from "next/cache";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import { paymentMethods, type Appointment, type PaymentMethod } from "@/lib/api/types";
import { text } from "@/lib/forms";

/** Server actions for Stage 5: the clinic day at the desk and in the doctor's room. */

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

/** A payment method from a form, or undefined for "not yet". Anything unknown is ignored rather than sent. */
function method(form: FormData, name = "payWith"): PaymentMethod | undefined {
  const value = text(form, name);
  return paymentMethods.find((m) => m === value);
}

async function post(slug: string, path: string, body: unknown, revalidate: string[]): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}${path}`, { method: "POST", session: area(slug), body });
  });
  for (const p of revalidate) revalidatePath(p);
  return state;
}

const deskPaths = (slug: string) => [`/${slug}/desk`, `/${slug}/desk/queues`];

export async function checkIn(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  return post(slug, `/desk/appointments/${id}/check-in`, { payWith: method(form) ?? null }, deskPaths(slug));
}

export async function undoCheckIn(slug: string, id: string, _: FormState): Promise<FormState> {
  return post(slug, `/desk/appointments/${id}/undo-check-in`, {}, deskPaths(slug));
}

export async function markNoShow(slug: string, id: string, _: FormState): Promise<FormState> {
  return post(slug, `/desk/appointments/${id}/no-show`, {}, deskPaths(slug));
}

export async function markRemainingNoShows(slug: string, _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    const result = await apiFetch<{ marked: number }>(`${base(slug)}/desk/no-shows`, { method: "POST", session: area(slug) });
    return { ok: true, data: { count: String(result.marked) } };
  });
  for (const p of deskPaths(slug)) revalidatePath(p);
  return state;
}

export async function takePayment(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const chosen = method(form, "method");
  if (!chosen) return { ok: false, message: "Choose how the fee was paid.", fieldErrors: { method: ["Choose how the fee was paid."] } };
  return post(slug, `/desk/appointments/${id}/payment`, { method: chosen }, deskPaths(slug));
}

export async function waiveFee(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  return post(slug, `/desk/appointments/${id}/waive-fee`, { note: text(form, "note") }, deskPaths(slug));
}

export async function addWalkIn(slug: string, patientId: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    const added = await apiFetch<Appointment>(`${base(slug)}/desk/walk-ins`, {
      method: "POST",
      session: area(slug),
      body: { patientId, doctorId: text(form, "doctorId"), reason: text(form, "reason"), payWith: method(form) ?? null },
    });
    return { ok: true, data: { token: String(added.tokenNumber ?? ""), doctor: added.doctor.fullName } };
  });
  revalidatePath(`/${slug}/desk/queues`);
  return state;
}

const doctorPath = (slug: string) => [`/${slug}/clinic`];

export async function callNext(slug: string, _: FormState): Promise<FormState> {
  return post(slug, `/me/doctor/queue/next`, {}, doctorPath(slug));
}

export async function startConsultation(slug: string, id: string, _: FormState): Promise<FormState> {
  return post(slug, `/me/doctor/appointments/${id}/start`, {}, doctorPath(slug));
}

export async function finishConsultation(slug: string, id: string, _: FormState): Promise<FormState> {
  return post(slug, `/me/doctor/appointments/${id}/complete`, {}, doctorPath(slug));
}
