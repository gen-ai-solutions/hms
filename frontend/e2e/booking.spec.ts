import { expect, test } from "@playwright/test";
import { bookableDoctor, hospitalWithManagement, registerPatient, uniquePhone, uniqueSlug } from "./helpers";

test("a patient books, moves and cancels an appointment; the desk books for a walk-in", async ({ browser }) => {
  const slug = uniqueSlug("book");
  const management = await hospitalWithManagement(browser, "Booking Test Hospital", slug);
  await bookableDoctor(management, slug, "Dr Ayesha Malik");

  // The patient books the doctor's fourth free time tomorrow or later.
  const patient = await (await browser.newContext()).newPage();
  await registerPatient(patient, slug, "Sana Khan");
  await patient.getByRole("link", { name: "Book", exact: true }).click();
  await patient.getByRole("link", { name: "Choose", exact: true }).first().click();
  await expect(patient.getByRole("heading", { name: "Book with Dr Ayesha Malik" })).toBeVisible();
  await patient.getByRole("link", { name: "Later" }).click();
  await patient.waitForURL(/from=/);
  await patient.locator('label:has(input[name="startsAt"])').nth(3).click();
  await patient.getByLabel("Reason for the visit (optional)").fill("Migraine");
  await patient.getByRole("button", { name: "Book appointment" }).click();
  await expect(patient.getByText("Your appointment is booked.")).toBeVisible();
  await expect(patient.getByTestId("appointment")).toHaveCount(1);

  // Move it to another time.
  await patient.getByRole("link", { name: "Change time" }).click();
  await patient.waitForURL(/reschedule=/);
  await patient.getByRole("link", { name: "Later" }).click();
  await patient.waitForURL(/from=.*reschedule=/);
  await expect(patient.getByRole("heading", { name: /Move your appointment/ })).toBeVisible();
  await patient.locator('label:has(input[name="startsAt"])').nth(10).click();
  await patient.getByRole("button", { name: "Move to this time" }).click();
  await expect(patient.getByText("Your appointment has been moved.")).toBeVisible();

  // The desk sees it on its day list and the patient's record.
  await management.goto(`/${slug}/desk/patients?search=Sana`);
  await management.getByRole("link", { name: "Sana Khan" }).click();
  await expect(management.getByRole("listitem").filter({ hasText: "Dr Ayesha Malik" })).toBeVisible();

  // Cancel it.
  patient.once("dialog", (d) => d.accept());
  await patient.getByRole("button", { name: "Cancel appointment" }).click();
  await expect(patient.getByText("No upcoming appointments.")).toBeVisible();

  // A walk-in registered at the desk and booked for tomorrow.
  await management.goto(`/${slug}/desk/patients`);
  await management.getByLabel("Full name").fill("Rashid Mahmood");
  await management.getByLabel("Phone number").fill(uniquePhone());
  await management.getByLabel("Date of birth").fill("1950-02-14");
  await management.getByLabel("Sex").selectOption("Male");
  await management.getByRole("button", { name: "Register patient" }).click();
  await expect(management.getByRole("heading", { name: "Rashid Mahmood" })).toBeVisible();
  await management.getByRole("button", { name: "Choose a time" }).click();
  await management.locator('label:has(input[name="startsAt"])').first().click();
  await management.getByRole("button", { name: "Book appointment" }).click();
  await expect(management.getByText("Booked.")).toBeVisible();

  // Later the same patient wants to use the website: the desk gives online access in person.
  await management.goto(`/${slug}/desk/patients?search=Rashid`);
  await management.getByRole("link", { name: "Rashid Mahmood" }).click();
  management.once("dialog", (d) => d.accept());
  await management.getByRole("button", { name: "Give online access" }).click();
  await expect(management.getByText("Show it once, in person")).toBeVisible();
  await management.getByRole("navigation").getByRole("link", { name: "Front desk" }).click();
  await expect(management.getByRole("heading", { name: "Front desk" })).toBeVisible();
});
