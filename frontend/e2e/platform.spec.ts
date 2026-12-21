import { expect, test } from "@playwright/test";
import { createHospital, loginAsPlatformOwner, uniqueSlug } from "./helpers";

test("platform owner adds, pauses and resumes a hospital", async ({ page, browser }) => {
  const slug = uniqueSlug("e2e");
  await loginAsPlatformOwner(page);
  await createHospital(page, "E2E General Hospital", slug);

  // It shows in the list.
  await page.goto(`/platform/hospitals?search=${slug}`);
  await expect(page.getByRole("link", { name: "E2E General Hospital" })).toBeVisible();

  // Its public page works for anyone.
  const visitor = await browser.newPage();
  await visitor.goto(`/${slug}`);
  await expect(visitor.getByRole("heading", { name: "E2E General Hospital" })).toBeVisible();

  // Pausing closes the public page.
  await page.getByRole("link", { name: "E2E General Hospital" }).click();
  page.once("dialog", (dialog) => dialog.accept());
  await page.getByRole("button", { name: "Pause hospital" }).click();
  await expect(page.getByText("This hospital is paused.")).toBeVisible();
  await visitor.reload();
  await expect(visitor.getByRole("heading", { name: "Service paused" })).toBeVisible();

  // Resuming reopens it.
  await page.getByRole("button", { name: "Resume hospital" }).click();
  await expect(page.getByText("This hospital is paused.")).toBeHidden();
  await visitor.reload();
  await expect(visitor.getByRole("heading", { name: "E2E General Hospital" })).toBeVisible();
});

test("wrong password shows an error and no session", async ({ page }) => {
  await page.goto("/platform/login");
  // An unknown number gets the same answer as a wrong password, without risking a lockout
  // of the real platform owner account between test runs.
  await page.getByLabel("Phone number").fill("03119999999");
  await page.getByLabel("Password").fill("definitely-wrong");
  await page.getByRole("button", { name: "Log in" }).click();
  await expect(page.getByText("Wrong phone number or password.")).toBeVisible();

  await page.goto("/platform/hospitals");
  await expect(page).toHaveURL(/\/platform\/login$/);
});

test("logging out returns to the login page", async ({ page }) => {
  await loginAsPlatformOwner(page);
  await page.getByRole("button", { name: "Log out" }).click();
  await expect(page).toHaveURL(/\/platform\/login$/);
  await page.goto("/platform/hospitals");
  await expect(page).toHaveURL(/\/platform\/login$/);
});

test("an unknown hospital address shows a friendly not-found page", async ({ page }) => {
  await page.goto("/no-such-hospital-here");
  await expect(page.getByRole("heading", { name: "Hospital not found" })).toBeVisible();
});
