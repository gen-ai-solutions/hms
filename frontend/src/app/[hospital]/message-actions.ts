"use server";

import { revalidatePath } from "next/cache";
import { apiFetch } from "@/lib/api/server";
import { ApiError, problemToFormState, type FormState } from "@/lib/api/problem";

/** Server actions for Stage 7: management's outbox. */
export async function retryMessage(slug: string, id: string, _: FormState): Promise<FormState> {
  try {
    await apiFetch(`/api/v1/h/${encodeURIComponent(slug)}/admin/messages/${id}/retry`, { method: "POST", session: { kind: "hospital", slug } });
  } catch (error) {
    if (error instanceof ApiError) return problemToFormState(error.problem);
    throw error;
  }
  revalidatePath(`/${slug}/messages`);
  return { ok: true };
}
