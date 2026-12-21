"use server";

import { redirect } from "next/navigation";
import { revalidatePath } from "next/cache";
import { apiFetch, clearSession } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { Me, PatientProfile, StaffSummary, StaffWithTemporaryPassword } from "@/lib/api/types";
import { bool, raw, text } from "@/lib/forms";
import { homeFor } from "@/lib/session";

/**
 * Server actions for everything inside a hospital. Each takes the hospital's address
 * name first (bound by the page), so the right session cookie and API path are used.
 */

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

export async function hospitalLogin(slug: string, _: FormState, form: FormData): Promise<FormState> {
  let me: Me | null = null;
  const state = await attempt(async () => {
    me = await apiFetch<Me>(`${base(slug)}/auth/login`, {
      method: "POST",
      body: { phone: text(form, "phone") ?? "", password: raw(form, "password") },
      storeSession: area(slug),
    });
  });
  if (!state.ok || !me) return state;
  redirect(homeFor(slug, me));
}

export async function registerPatient(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch<Me>(`${base(slug)}/auth/register`, {
      method: "POST",
      body: {
        fullName: text(form, "fullName") ?? "",
        phone: text(form, "phone") ?? "",
        password: raw(form, "password"),
        dateOfBirth: text(form, "dateOfBirth"),
        sex: text(form, "sex"),
        email: text(form, "email"),
      },
      storeSession: area(slug),
    });
  });
  if (!state.ok) return state;
  redirect(`/${slug}/home`);
}

export async function hospitalLogout(slug: string) {
  try {
    await apiFetch(`${base(slug)}/auth/logout`, { method: "POST", session: area(slug) });
  } catch {
    // Already logged out on the server, or the API is down: clear the cookie anyway.
  }
  await clearSession(area(slug));
  redirect(`/${slug}/login`);
}

export async function changeHospitalPassword(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch<Me>(`${base(slug)}/auth/change-password`, {
      method: "POST",
      body: { currentPassword: raw(form, "currentPassword"), newPassword: raw(form, "newPassword") },
      session: area(slug),
      storeSession: area(slug),
    });
  });
  if (!state.ok) return state;
  redirect(`/${slug}/home?password=changed`);
}

export async function requestResetCode(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const phone = text(form, "phone") ?? "";
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/auth/forgot-password`, { method: "POST", body: { phone } });
  });
  if (!state.ok) return state;
  redirect(`/${slug}/reset-password?phone=${encodeURIComponent(phone)}&sent=1`);
}

export async function resetPassword(slug: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/auth/reset-password`, {
      method: "POST",
      body: { phone: text(form, "phone") ?? "", code: text(form, "code") ?? "", newPassword: raw(form, "newPassword") },
    });
  });
  if (!state.ok) return state;
  redirect(`/${slug}/login?reset=1`);
}

// ----- My records (patients) -----

export async function addFamilyMember(slug: string, _: FormState, form: FormData): Promise<FormState> {
  let created: PatientProfile | null = null;
  const state = await attempt(async () => {
    created = await apiFetch<PatientProfile>(`${base(slug)}/me/patients`, {
      method: "POST",
      session: area(slug),
      body: {
        fullName: text(form, "fullName") ?? "",
        dateOfBirth: text(form, "dateOfBirth"),
        sex: text(form, "sex"),
        phone: text(form, "phone"),
      },
    });
  });
  if (!state.ok || !created) return state;
  revalidatePath(`/${slug}/records`);
  redirect(`/${slug}/records/${(created as PatientProfile).id}?added=1`);
}

/** Reads the allergy checkboxes: `allergy:<code>` ticked, with `severity:<code>` beside it. */
function readAllergies(form: FormData) {
  const allergies: { code: string; severity: string; description?: string | null }[] = [];
  for (const [key, value] of form.entries()) {
    if (!key.startsWith("allergy:") || value !== "on") continue;
    const code = key.slice("allergy:".length);
    allergies.push({ code, severity: text(form, `severity:${code}`) ?? "Unknown" });
  }
  const other = text(form, "otherAllergy");
  if (other) {
    for (const description of other.split(/[,\n]/).map((s) => s.trim()).filter(Boolean)) {
      allergies.push({ code: "other", severity: "Unknown", description });
    }
  }
  return allergies;
}

export async function updateMyPatient(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const contactName = text(form, "contactName");
  const contactPhone = text(form, "contactPhone");
  const nationalId = bool(form, "removeNationalId") ? "" : text(form, "nationalId");
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/me/patients/${id}`, {
      method: "PUT",
      session: area(slug),
      body: {
        fullName: text(form, "fullName") ?? "",
        phone: text(form, "phone") ?? "",
        email: text(form, "email"),
        dateOfBirth: text(form, "dateOfBirth"),
        sex: text(form, "sex"),
        bloodGroup: text(form, "bloodGroup"),
        allergies: readAllergies(form),
        noKnownAllergies: bool(form, "noKnownAllergies"),
        emergencyContact:
          contactName || contactPhone
            ? { name: contactName ?? "", relationship: text(form, "contactRelationship") ?? "", phone: contactPhone ?? "" }
            : null,
        nationalId,
        receiveReminders: bool(form, "receiveReminders"),
      },
    });
  });
  revalidatePath(`/${slug}/records`);
  revalidatePath(`/${slug}/records/${id}`);
  return state;
}

// ----- Staff accounts (management) -----

export async function createStaff(slug: string, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    const created = await apiFetch<StaffWithTemporaryPassword>(`${base(slug)}/staff`, {
      method: "POST",
      session: area(slug),
      body: {
        fullName: text(form, "fullName") ?? "",
        phone: text(form, "phone") ?? "",
        role: text(form, "role") ?? "",
        email: text(form, "email"),
      },
    });
    revalidatePath(`/${slug}/staff`);
    return {
      ok: true,
      data: { id: created.staff.id, name: created.staff.fullName, temporaryPassword: created.temporaryPassword },
    };
  });
}

export async function updateStaff(slug: string, id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch<StaffSummary>(`${base(slug)}/staff/${id}`, {
      method: "PUT",
      session: area(slug),
      body: { fullName: text(form, "fullName") ?? "", role: text(form, "role") ?? "", email: text(form, "email") },
    });
  });
  revalidatePath(`/${slug}/staff`);
  revalidatePath(`/${slug}/staff/${id}`);
  return state;
}

export async function changeStaffStatus(slug: string, id: string, action: "disable" | "enable", _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`${base(slug)}/staff/${id}/${action}`, { method: "POST", session: area(slug) });
  });
  revalidatePath(`/${slug}/staff`);
  revalidatePath(`/${slug}/staff/${id}`);
  return state;
}

export async function resetStaffPassword(slug: string, id: string, _: FormState): Promise<FormState> {
  return attempt(async () => {
    const result = await apiFetch<StaffWithTemporaryPassword>(`${base(slug)}/staff/${id}/reset-password`, {
      method: "POST",
      session: area(slug),
    });
    revalidatePath(`/${slug}/staff/${id}`);
    return { ok: true, data: { name: result.staff.fullName, temporaryPassword: result.temporaryPassword } };
  });
}
