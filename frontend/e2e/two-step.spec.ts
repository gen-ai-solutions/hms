import { expect, test } from "@playwright/test";
import { bookableDoctor, firstLogin, GOOD_PASSWORD, hospitalWithManagement, uniqueSlug } from "./helpers";
import { totp } from "./totp";

test("a doctor turns on two-step login, logs in with a code, and management turns it off for a lost phone", async ({ browser }) => {
  const slug = uniqueSlug("2fa");
  const management = await hospitalWithManagement(browser, "Two Step Hospital", slug);
  const login = await bookableDoctor(management, slug, "Dr Nadia Karim");

  const doctor = await (await browser.newContext()).newPage();
  await firstLogin(doctor, slug, login.phone, login.temporary);
  await doctor.getByRole("navigation").getByRole("link", { name: "Account" }).click();
  await doctor.getByRole("link", { name: "Set up two-step login" }).click();
  await doctor.getByRole("button", { name: "Set up two-step login" }).click();
  const key = (await doctor.getByTestId("two-step-key").textContent())!.trim();
  await expect(doctor.getByRole("link", { name: /Open in authenticator app/ })).toHaveAttribute("href", /^otpauth:\/\/totp\//);
  await doctor.getByLabel("Code from the app").fill(totp(key));
  await doctor.getByRole("button", { name: "Turn on two-step login" }).click();
  await expect(doctor.getByText("Two-step login is on.")).toBeVisible();
  await expect(doctor.getByTestId("recovery-codes").locator("li")).toHaveCount(10);

  // Log out and back in: the password alone is not enough.
  await doctor.getByRole("button", { name: "Log out" }).click();
  await doctor.getByLabel("Phone number").fill(login.phone);
  await doctor.getByLabel("Password").fill(GOOD_PASSWORD);
  await doctor.getByRole("button", { name: "Log in" }).click();
  await expect(doctor.getByText("Enter the 6-digit code from your authenticator app.")).toBeVisible();
  await doctor.getByLabel("Code", { exact: true }).fill("000000" === totp(key) ? "111111" : "000000");
  await doctor.getByRole("button", { name: "Continue" }).click();
  await expect(doctor.getByText(/That code is not right/)).toBeVisible();
  // The code used to turn it on cannot be used again, so take the next one.
  await doctor.getByLabel("Code", { exact: true }).fill(totp(key, Date.now() + 30_000));
  await doctor.getByRole("button", { name: "Continue" }).click();
  await expect(doctor.getByRole("heading", { name: /^Welcome,/ })).toBeVisible();

  // The doctor loses their phone. Management turns two-step off from the staff page.
  await management.getByRole("navigation").getByRole("link", { name: "Staff" }).click();
  await management.getByRole("link", { name: "Dr Nadia Karim" }).click();
  management.once("dialog", (d) => d.accept());
  await management.getByRole("button", { name: "Turn off two-step" }).click();
  await expect(management.getByText(/Two-step login is off for Dr Nadia Karim/)).toBeVisible();

  // The doctor was logged out everywhere, and can now log in with the password alone.
  await doctor.reload();
  await expect(doctor.getByRole("button", { name: "Log in" })).toBeVisible();
  await doctor.getByLabel("Phone number").fill(login.phone);
  await doctor.getByLabel("Password").fill(GOOD_PASSWORD);
  await doctor.getByRole("button", { name: "Log in" }).click();
  await expect(doctor.getByRole("heading", { name: /^Welcome,/ })).toBeVisible();
});
