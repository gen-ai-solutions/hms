"use server";

import { redirect } from "next/navigation";
import { revalidatePath } from "next/cache";
import { apiFetch, clearSession } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { HospitalDetails, Me, StaffWithTemporaryPassword } from "@/lib/api/types";
import { int, raw, text } from "@/lib/forms";

const platform = { kind: "platform" } as const;

/** Runs an API call and turns an API failure into form state; other errors still throw. */
async function attempt(work: () => Promise<FormState | void>): Promise<FormState> {
  try {
    return (await work()) ?? { ok: true };
  } catch (error) {
    if (error instanceof ApiError) return problemToFormState(error.problem);
    throw error;
  }
}

export async function platformLogin(_: FormState, form: FormData): Promise<FormState> {
  let me: Me | null = null;
  const state = await attempt(async () => {
    me = await apiFetch<Me>("/api/v1/platform/auth/login", {
      method: "POST",
      body: { phone: text(form, "phone") ?? "", password: raw(form, "password") },
      storeSession: platform,
    });
  });
  if (!state.ok || !me) return state;
  redirect((me as Me).mustChangePassword ? "/platform/account/password" : "/platform/hospitals");
}

export async function platformLogout() {
  try {
    await apiFetch("/api/v1/platform/auth/logout", { method: "POST", session: platform });
  } catch {
    // Already logged out on the server, or the API is down: clear the cookie anyway.
  }
  await clearSession(platform);
  redirect("/platform/login");
}

export async function changePlatformPassword(_: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    await apiFetch<Me>("/api/v1/platform/auth/change-password", {
      method: "POST",
      body: { currentPassword: raw(form, "currentPassword"), newPassword: raw(form, "newPassword") },
      session: platform,
      storeSession: platform,
    });
  });
}

export async function createHospital(_: FormState, form: FormData): Promise<FormState> {
  let created: HospitalDetails | null = null;
  const state = await attempt(async () => {
    created = await apiFetch<HospitalDetails>("/api/v1/platform/hospitals", {
      method: "POST",
      session: platform,
      body: {
        name: text(form, "name") ?? "",
        slug: text(form, "slug") ?? "",
        plan: text(form, "plan") ?? "Basic",
        timeZoneId: text(form, "timeZoneId"),
        contactPhone: text(form, "contactPhone"),
        contactEmail: text(form, "contactEmail"),
        address: text(form, "address"),
        city: text(form, "city"),
      },
    });
  });
  if (!state.ok || !created) return state;
  revalidatePath("/platform/hospitals");
  redirect(`/platform/hospitals/${(created as HospitalDetails).id}?created=1`);
}

export async function updateHospital(id: string, _: FormState, form: FormData): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`/api/v1/platform/hospitals/${id}`, {
      method: "PUT",
      session: platform,
      body: {
        name: text(form, "name") ?? "",
        timeZoneId: text(form, "timeZoneId"),
        contactPhone: text(form, "contactPhone"),
        contactEmail: text(form, "contactEmail"),
        address: text(form, "address"),
        city: text(form, "city"),
      },
    });
  });
  revalidatePath(`/platform/hospitals/${id}`);
  return state;
}

export async function changeHospitalPlan(id: string, _: FormState, form: FormData): Promise<FormState> {
  const useDefaults = form.get("useDefaults") === "on";
  const state = await attempt(async () => {
    await apiFetch(`/api/v1/platform/hospitals/${id}/plan`, {
      method: "PUT",
      session: platform,
      body: {
        plan: text(form, "plan") ?? "Basic",
        limits: useDefaults
          ? null
          : {
              maxDoctors: int(form, "maxDoctors"),
              maxStaff: int(form, "maxStaff"),
              maxMonthlyAppointments: int(form, "maxMonthlyAppointments"),
            },
      },
    });
  });
  revalidatePath(`/platform/hospitals/${id}`);
  return state;
}

export async function changeHospitalStatus(id: string, action: "pause" | "resume" | "remove", _: FormState): Promise<FormState> {
  const state = await attempt(async () => {
    await apiFetch(`/api/v1/platform/hospitals/${id}/${action}`, { method: "POST", session: platform });
  });
  revalidatePath(`/platform/hospitals/${id}`);
  revalidatePath("/platform/hospitals");
  return state;
}

export async function createManagementAccount(hospitalId: string, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    const created = await apiFetch<StaffWithTemporaryPassword>(`/api/v1/platform/hospitals/${hospitalId}/management-accounts`, {
      method: "POST",
      session: platform,
      body: { fullName: text(form, "fullName") ?? "", phone: text(form, "phone") ?? "", email: text(form, "email") },
    });
    revalidatePath(`/platform/hospitals/${hospitalId}`);
    return { ok: true, data: { name: created.staff.fullName, temporaryPassword: created.temporaryPassword } };
  });
}
