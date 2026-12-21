"use server";

import QRCode from "qrcode";
import { revalidatePath } from "next/cache";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";
import type { SessionArea } from "@/lib/api/cookies";
import type { TwoStepSetup } from "@/lib/api/types";
import { raw, text } from "@/lib/forms";

/** Two-step login settings, for the platform owner and for anyone in a hospital. */

const authPath = (area: SessionArea) =>
  area.kind === "platform" ? "/api/v1/platform/auth/two-step" : `/api/v1/h/${encodeURIComponent(area.slug)}/auth/two-step`;
const pagePath = (area: SessionArea) => (area.kind === "platform" ? "/platform/account/two-step" : `/${area.slug}/account/two-step`);

async function attempt(work: () => Promise<FormState>): Promise<FormState> {
  try {
    return await work();
  } catch (error) {
    if (error instanceof ApiError) return problemToFormState(error.problem);
    throw error;
  }
}

/** A new key for the app, with its QR code drawn on the server (nothing leaves for a QR service). */
export async function startTwoStepSetup(area: SessionArea, _: FormState, __?: FormData): Promise<FormState> {
  return attempt(async () => {
    const setup = await apiFetch<TwoStepSetup>(`${authPath(area)}/setup`, { method: "POST", session: area });
    const qrSvg = await QRCode.toString(setup.authenticatorUri, { type: "svg", margin: 1, errorCorrectionLevel: "M" });
    return { ok: true, data: { sharedKey: setup.sharedKey, authenticatorUri: setup.authenticatorUri, qrSvg } };
  });
}

/** Turns it on. The recovery codes come back once, joined by new lines, for the form to show. */
export async function enableTwoStep(area: SessionArea, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    const result = await apiFetch<{ codes: string[] }>(`${authPath(area)}/enable`, {
      method: "POST",
      body: { code: text(form, "code") ?? "" },
      session: area,
    });
    return { ok: true, data: { codes: result.codes.join("\n") } };
  });
}

export async function renewRecoveryCodes(area: SessionArea, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    const result = await apiFetch<{ codes: string[] }>(`${authPath(area)}/recovery-codes`, {
      method: "POST",
      body: { password: raw(form, "password") },
      session: area,
    });
    return { ok: true, data: { codes: result.codes.join("\n") } };
  });
}

export async function disableTwoStep(area: SessionArea, _: FormState, form: FormData): Promise<FormState> {
  return attempt(async () => {
    await apiFetch(`${authPath(area)}/disable`, { method: "POST", body: { password: raw(form, "password") }, session: area });
    revalidatePath(pagePath(area));
    return { ok: true };
  });
}
