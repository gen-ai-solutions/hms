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

/** A random Pakistani mobile number, unique enough for one test run. */
export function uniquePhone() {
  return `0346${Math.floor(1_000_000 + Math.random() * 8_999_999)}`;
}

export const GOOD_PASSWORD = "e2e-good-password-1";

/** Logs in at a hospital with a temporary password and chooses GOOD_PASSWORD. */
export async function firstLogin(page: Page, slug: string, phone: string, temporary: string) {
  await page.goto(`/${slug}/login`);
  await page.getByLabel("Phone number").fill(phone);
  await page.getByLabel("Password").fill(temporary);
  await page.getByRole("button", { name: "Log in" }).click();
  await expect(page.getByText("Your account was created with a temporary password.")).toBeVisible();
  await page.getByLabel("Current password").fill(temporary);
  await page.getByLabel("New password").fill(GOOD_PASSWORD);
  await page.getByRole("button", { name: "Change password" }).click();
  await expect(page.getByRole("heading", { name: /^Welcome,/ })).toBeVisible();
}

/** Platform owner creates a hospital with a management account; returns the management page, signed in. */
export async function hospitalWithManagement(browser: import("@playwright/test").Browser, name: string, slug: string) {
  const owner = await (await browser.newContext()).newPage();
  await loginAsPlatformOwner(owner);
  await createHospital(owner, name, slug);
  const phone = uniquePhone();
  await owner.getByLabel("Name", { exact: true }).last().fill("Mona Management");
  await owner.getByLabel("Phone number").last().fill(phone);
  await owner.getByRole("button", { name: "Add management account" }).click();
  const temporary = (await owner.getByTestId("temporary-password").textContent())!.trim();
  const management = await (await browser.newContext()).newPage();
  await firstLogin(management, slug, phone, temporary);
  return management;
}

/** Management adds a department and a doctor with a session every day (00:00-23:45), so slots always exist. */
/** A department and a doctor with sessions every day; returns the doctor's login for their first sign-in. */
export async function bookableDoctor(management: Page, slug: string, name: string) {
  await management.goto(`/${slug}/departments/new`);
  await management.getByLabel("Name", { exact: true }).fill(`Clinic ${Math.floor(Math.random() * 100000)}`);
  await management.getByRole("button", { name: "Add department" }).click();
  await expect(management.getByRole("button", { name: "Close department" })).toBeVisible();
  await management.goto(`/${slug}/doctors/new`);
  await management.getByLabel("Name", { exact: true }).fill(name);
  const phone = uniquePhone();
  await management.getByLabel("Phone number").fill(phone);
  await management.getByLabel("Specialty").fill("General practice");
  await management.getByLabel("PMDC registration number").fill(`${Math.floor(Math.random() * 90000) + 10000}-P`);
  await management.getByLabel("Consultation fee (PKR)").fill("1500");
  await management.getByRole("button", { name: "Add doctor" }).click();
  await expect(management.getByText("Doctor added.")).toBeVisible();
  const temporary = (await management.getByTestId("temporary-password").textContent())!.trim();
  await management.getByRole("link", { name: "Weekly schedule" }).click();
  for (let i = 0; i < 7; i++) await management.getByRole("button", { name: "Add a period" }).click();
  const rows = management.getByTestId("hours-row");
  const days = ["Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday"];
  for (let i = 0; i < 7; i++) {
    await rows.nth(i).getByLabel("Day").selectOption(days[i]);
    await rows.nth(i).getByLabel("From").fill("00:00");
    await rows.nth(i).getByLabel("To", { exact: true }).fill("23:45");
  }
  await management.getByRole("button", { name: "Save schedule" }).click();
  await expect(management.getByText("Schedule saved.")).toBeVisible();
  return { phone, temporary };
}

export async function registerPatient(page: Page, slug: string, name: string) {
  await page.goto(`/${slug}/register`);
  await page.getByLabel("Full name").fill(name);
  await page.getByLabel("Phone number").fill(uniquePhone());
  await page.getByLabel("Date of birth").fill("1990-04-01");
  await page.getByLabel("Sex").selectOption("Female");
  await page.getByLabel("Choose a password").fill(GOOD_PASSWORD);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByRole("heading", { name: `Welcome, ${name}` })).toBeVisible();
}
