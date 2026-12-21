import "server-only";
import { notFound } from "next/navigation";
import type { HospitalProfile } from "@/lib/api/types";
import { lookupHospital } from "@/lib/hospital";

/** The hospital for a page, or the not-found page. A paused hospital also shows not found
 * inside the app (the public page explains the pause). */
export async function hospitalOrNotFound(slug: string): Promise<HospitalProfile> {
  const lookup = await lookupHospital(slug);
  if (lookup.state !== "ok") notFound();
  return lookup.hospital;
}
