import { expect, type Page } from "@playwright/test";

export const PLATFORM_PHONE = process.env.E2E_PLATFORM_PHONE ?? "03000000000";
export const PLATFORM_PASSWORD = process.env.E2E_PLATFORM_PASSWORD ?? "platform-dev-only-2026";

/** A unique, valid hospital address name for this run. */
export function uniqueSlug(prefix: string) {
  return `${prefix}-${Date.now().toString(36)}${Math.floor(Math.random() * 1000)}`.slice(0, 40);
}

export async function loginAsPlatformOwner(page: Page) {
  await page.goto("/platform/login");
  await page.getByLabel("Phone number").fill(PLATFORM_PHONE);
  await page.getByLabel("Password").fill(PLATFORM_PASSWORD);
  await page.getByRole("button", { name: "Log in" }).click();
  await expect(page.getByRole("heading", { name: "Hospitals" })).toBeVisible();
}

export async function createHospital(page: Page, name: string, slug: string) {
  await page.goto("/platform/hospitals/new");
  await page.getByLabel("Name", { exact: true }).fill(name);
  await page.getByLabel("Address name").fill(slug);
  await page.getByLabel("City").fill("Karachi");
  await page.getByRole("button", { name: "Add hospital" }).click();
  await expect(page.getByText("Hospital added.")).toBeVisible();
}
