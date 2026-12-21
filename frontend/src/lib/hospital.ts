import "server-only";
import { cache } from "react";
import { apiFetch } from "@/lib/api/server";
import { ApiError } from "@/lib/api/problem";
import type { HospitalProfile } from "@/lib/api/types";

export type HospitalLookup =
  | { state: "ok"; hospital: HospitalProfile }
  | { state: "not_found" }
  | { state: "paused" };

/** The hospital for a URL's first segment. Cached per request, so layout and page share one call. */
export const lookupHospital = cache(async (slug: string): Promise<HospitalLookup> => {
  try {
    const hospital = await apiFetch<HospitalProfile>(`/api/v1/h/${encodeURIComponent(slug)}`);
    return { state: "ok", hospital };
  } catch (error) {
    if (error instanceof ApiError && error.code === "hospital_paused") return { state: "paused" };
    if (error instanceof ApiError && error.status === 404) return { state: "not_found" };
    throw error;
  }
});
