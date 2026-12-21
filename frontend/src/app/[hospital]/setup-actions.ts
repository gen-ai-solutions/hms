"use server";

import { revalidatePath } from "next/cache";
import { redirect } from "next/navigation";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { CreatedDoctor, DepartmentAdmin } from "@/lib/api/types";
import { bool, int, text } from "@/lib/forms";
import { parseHours } from "@/lib/hours";

/** Server actions for Stage 3: settings, holidays, departments, doctors, schedules, time off. */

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

async function call(slug: string, path: string, method: "POST" | "PUT" | "DELETE", body?: unknown) {
  return apiFetch(`${base(slug)}${path}`, { method, body, session: area(slug) });
}

export async function saveSettings(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, "/admin/settings", "PUT", {
      openingHours: parseHours(form.get("openingHours")),
      cancellationCutoffMinutes: int(form, "cancellationCutoffMinutes"),
      bookingWindowDays: int(form, "bookingWindowDays"),
      minimumNoticeMinutes: int(form, "minimumNoticeMinutes"),
      sendReminders: form.get("sendReminders") === "on",
    });
  });
  revalidatePath(`/${slug}/setup`);
  return state;
}

export async function addHoliday(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, "/admin/holidays", "POST", { date: text(form, "date"), name: text(form, "name") ?? "" });
  });
  revalidatePath(`/${slug}/setup`);
  return state;
}

export async function deleteHoliday(slug: string, id: string) {
  await call(slug, `/admin/holidays/${id}`, "DELETE");
  revalidatePath(`/${slug}/setup`);
}

function departmentBody(form: FormData) {
  const hours = parseHours(form.get("openingHours"));
  return { name: text(form, "name") ?? "", description: text(form, "description"), openingHours: hours.length ? hours : null };
}

export async function createDepartment(slug: string, _: FormState, form: FormData): Promise<FormState> {
  let created: DepartmentAdmin | null = null;
  const state = await attempt(async () => {
    created = (await call(slug, "/admin/departments", "POST", departmentBody(form))) as DepartmentAdmin;
  });
  if (!state.ok || !created) return state;
  revalidatePath(`/${slug}/departments`);
  redirect(`/${slug}/departments/${(created as DepartmentAdmin).id}`);
}

export async function updateDepartment(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/departments/${id}`, "PUT", departmentBody(form));
  });
  revalidatePath(`/${slug}/departments/${id}`);
  return state;
}

export async function setDepartmentManagers(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const userIds = form.getAll("managerIds").filter((v): v is string => typeof v === "string");
  const state = await attempt(async () => {
    await call(slug, `/admin/departments/${id}/managers`, "PUT", { userIds });
  });
  revalidatePath(`/${slug}/departments/${id}`);
  return state;
}

export async function setDepartmentActive(slug: string, id: string, active: boolean, _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/departments/${id}/${active ? "activate" : "deactivate"}`, "POST");
  });
  revalidatePath(`/${slug}/departments/${id}`);
  revalidatePath(`/${slug}/departments`);
  return state;
}

function profileBody(form: FormData) {
  return {
    departmentId: text(form, "departmentId"),
    specialty: text(form, "specialty") ?? "",
    qualifications: text(form, "qualifications"),
    registrationNumber: text(form, "registrationNumber") ?? "",
    consultationFee: int(form, "consultationFee") ?? 0,
    slotMinutes: int(form, "slotMinutes") ?? 15,
    bio: text(form, "bio"),
  };
}

export async function createDoctor(slug: string, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    const existing = text(form, "accountChoice") === "existing";
    const created = (await call(slug, "/admin/doctors", "POST", {
      ...profileBody(form),
      userId: existing ? text(form, "userId") : null,
      newAccount: existing ? null : { fullName: text(form, "fullName") ?? "", phone: text(form, "phone") ?? "", email: text(form, "email") },
    })) as CreatedDoctor;
    revalidatePath(`/${slug}/doctors`);
    return {
      ok: true,
      data: { id: created.doctor.id, name: created.doctor.fullName, temporaryPassword: created.temporaryPassword ?? "" },
    };
  });
}

export async function updateDoctor(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/doctors/${id}`, "PUT", { ...profileBody(form), isAcceptingBookings: bool(form, "isAcceptingBookings") });
  });
  revalidatePath(`/${slug}/doctors/${id}`);
  return state;
}

export async function saveSchedule(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/doctors/${id}/schedule`, "PUT", { sessions: parseHours(form.get("sessions")) });
  });
  revalidatePath(`/${slug}/doctors/${id}`);
  return state;
}

function timeOffBody(form: FormData) {
  return {
    startDate: text(form, "startDate"),
    endDate: text(form, "endDate") ?? text(form, "startDate"),
    startTime: text(form, "startTime"),
    endTime: text(form, "endTime"),
    reason: text(form, "reason"),
  };
}

export async function addTimeOffForDoctor(slug: string, doctorId: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/doctors/${doctorId}/time-off`, "POST", timeOffBody(form));
  });
  revalidatePath(`/${slug}/doctors/${doctorId}`);
  revalidatePath(`/${slug}/time-off`);
  return state;
}

export async function decideTimeOff(slug: string, id: string, decision: "approve" | "decline" | "cancel", _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/admin/time-off/${id}/${decision}`, "POST", decision === "cancel" ? undefined : { note: text(form, "note") });
  });
  revalidatePath(`/${slug}/time-off`);
  return state;
}

export async function requestTimeOff(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, "/me/doctor/time-off", "POST", timeOffBody(form));
  });
  revalidatePath(`/${slug}/my-schedule`);
  return state;
}

export async function cancelMyTimeOff(slug: string, id: string, _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    await call(slug, `/me/doctor/time-off/${id}/cancel`, "POST");
  });
  revalidatePath(`/${slug}/my-schedule`);
  return state;
}
