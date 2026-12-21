import "server-only";
import { redirect } from "next/navigation";
import { apiFetchOrNull } from "@/lib/api/server";
import type { Me } from "@/lib/api/types";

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
