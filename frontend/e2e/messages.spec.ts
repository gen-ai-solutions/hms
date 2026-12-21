import { expect, test } from "@playwright/test";
import { bookableDoctor, hospitalWithManagement, registerPatient, uniqueSlug } from "./helpers";

test("a booking queues a confirmation that management sees being sent, and reminders can be turned off", async ({ browser }) => {
  const slug = uniqueSlug("msg");
  const management = await hospitalWithManagement(browser, "Messages Hospital", slug);
  await bookableDoctor(management, slug, "Dr Bushra Iqbal");

  const patient = await (await browser.newContext()).newPage();
  await registerPatient(patient, slug, "Zainab Ali");
  await patient.getByRole("link", { name: "Book", exact: true }).click();
  await patient.getByRole("link", { name: "Choose", exact: true }).first().click();
  await patient.getByRole("link", { name: "Later" }).click();
  await patient.waitForURL(/from=/);
  await patient.locator('label:has(input[name="startsAt"])').nth(2).click();
  await patient.getByRole("button", { name: "Book appointment" }).click();
  await expect(patient.getByText("Your appointment is booked.")).toBeVisible();

  // The dispatcher runs every few seconds; the confirmation moves from waiting to sent.
  await management.goto(`/${slug}/messages`);
  const confirmation = management.getByTestId("outbox-row").filter({ hasText: "Appointment booked: Dr Bushra Iqbal" });
  await expect(confirmation).toBeVisible();
  await expect(async () => {
    await management.reload();
    await expect(management.getByTestId("outbox-row").filter({ hasText: "Appointment booked: Dr Bushra Iqbal" })).toContainText("Sent");
  }).toPass({ timeout: 45_000 });
  await expect(management.getByTestId("outbox-row").filter({ hasText: "Reminder, 24 hours" })).toContainText("Waiting");

  // Management turns reminders off for the hospital.
  await management.goto(`/${slug}/setup`);
  await management.getByLabel(/Send appointment reminders/).uncheck();
  await management.getByRole("button", { name: "Save" }).first().click();
  await expect(management.getByText("Saved.")).toBeVisible();
  await management.reload();
  await expect(management.getByLabel(/Send appointment reminders/)).not.toBeChecked();
});
