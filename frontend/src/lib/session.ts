import "server-only";
import { redirect } from "next/navigation";
import { apiFetchOrNull } from "@/lib/api/server";
import type { Me, UserRole } from "@/lib/api/types";

/** The signed-in platform owner, or null. */
export async function getPlatformUser(): Promise<Me | null> {
  return apiFetchOrNull<Me>("/api/v1/platform/auth/me", { session: { kind: "platform" } });
}

/**
 * For pages in the platform area: sends anyone not signed in to the login page, and a
 * user with a temporary password to the change-password page first. The API enforces
 * the same rules; this only gives people the right screen.
 */
export async function requirePlatformUser(options: { allowPasswordChange?: boolean } = {}): Promise<Me> {
  const user = await getPlatformUser();
  if (!user || user.role !== "PlatformOwner") redirect("/platform/login");
  if (user.mustChangePassword && !options.allowPasswordChange) redirect("/platform/account/password");
  return user;
}

/** The user signed in to a hospital, or null. */
export async function getHospitalUser(slug: string): Promise<Me | null> {
  return apiFetchOrNull<Me>(`/api/v1/h/${encodeURIComponent(slug)}/auth/me`, { session: { kind: "hospital", slug } });
}

/** Where each role lands after logging in. */
export function homeFor(slug: string, user: Pick<Me, "mustChangePassword">): string {
  return user.mustChangePassword ? `/${slug}/account/password` : `/${slug}/home`;
}

/**
 * For pages inside a hospital: not signed in goes to the hospital's login, a temporary
 * password goes to the change-password page, and a role that may not see the page goes
 * home. The API enforces the same rules on every call.
 */
export async function requireHospitalUser(
  slug: string,
  options: { roles?: UserRole[]; allowPasswordChange?: boolean } = {},
): Promise<Me> {
  const user = await getHospitalUser(slug);
  if (!user) redirect(`/${slug}/login`);
  if (user.mustChangePassword && !options.allowPasswordChange) redirect(`/${slug}/account/password`);
  if (options.roles && !options.roles.includes(user.role)) redirect(`/${slug}/home`);
  return user;
}
