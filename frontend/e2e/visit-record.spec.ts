import { expect, test } from "@playwright/test";
import { bookableDoctor, firstLogin, hospitalWithManagement, registerPatient, uniqueSlug } from "./helpers";

test("the doctor records and signs a visit; the patient reads the summary without the notes; the desk sees the follow-up", async ({ browser }) => {
  const slug = uniqueSlug("visit");
  const management = await hospitalWithManagement(browser, "Visit Record Hospital", slug);
  const doctorLogin = await bookableDoctor(management, slug, "Dr Nadia Hussain");

  const patient = await (await browser.newContext()).newPage();
  await registerPatient(patient, slug, "Sana Khan");

  // The patient walks in; the desk adds her to today's queue.
  await management.goto(`/${slug}/desk/patients?search=Sana`);
  await management.getByRole("link", { name: "Sana Khan" }).click();
  await management.getByRole("button", { name: "Add walk-in" }).click();
  await expect(management.getByText("Added. Token 1 for Dr Nadia Hussain.")).toBeVisible();

  // The doctor calls her in and writes the visit.
  const doctor = await (await browser.newContext()).newPage();
  await firstLogin(doctor, slug, doctorLogin.phone, doctorLogin.temporary);
  await doctor.getByRole("navigation").getByRole("link", { name: "My day" }).click();
  await doctor.getByRole("button", { name: "Call next patient" }).click();
  await doctor.getByRole("link", { name: "Visit record" }).click();
  await expect(doctor.getByTestId("patient-banner")).toContainText("Sana Khan");
  await expect(doctor.getByTestId("patient-banner")).toContainText("No allergies recorded");

  await doctor.getByLabel("Temperature (°C)").fill("38.2");
  await doctor.getByLabel("Pulse (per minute)").fill("92");
  await doctor.getByLabel("Complaint").fill("Sore throat and fever for three days");
  await doctor.getByLabel("Clinical notes (doctors only)").fill("Tonsils enlarged with exudate. No cervical nodes.");
  await doctor.getByLabel("Diagnosis", { exact: true }).fill("Acute tonsillitis");
  await doctor.getByLabel("ICD-10 code (optional)").fill("j03.9");
  await doctor.getByRole("button", { name: "Add a medicine" }).click();
  await doctor.getByLabel("Medicine and strength").fill("Azithromycin 500 mg");
  await doctor.getByLabel("Dose").fill("1 tablet");
  await doctor.getByLabel("How often").fill("once a day");
  await doctor.getByLabel("Days").fill("3");
  await doctor.getByLabel("Advice for the patient").fill("Warm salt-water gargles. Plenty of fluids.");
  const followUp = new Date(Date.now() + 7 * 86_400_000 + 5 * 3_600_000).toISOString().slice(0, 10);
  await doctor.getByLabel("Follow-up on").fill(followUp);
  await doctor.getByRole("button", { name: "Save draft" }).click();
  await expect(doctor.getByText("Draft saved.")).toBeVisible();

  doctor.once("dialog", (d) => d.accept());
  await doctor.getByRole("button", { name: "Sign visit" }).click();
  await expect(doctor.getByRole("button", { name: "Add addendum" })).toBeVisible();
  await expect(doctor.getByText("Tonsils enlarged with exudate.")).toBeVisible();

  // The patient reads the summary: the prescription and advice, never the clinical notes.
  await patient.getByRole("navigation").getByRole("link", { name: "My visits" }).click();
  await patient.getByTestId("my-visit").getByRole("link").click();
  await expect(patient.getByTestId("prescription")).toContainText("Azithromycin 500 mg");
  await expect(patient.getByText("Warm salt-water gargles.")).toBeVisible();
  await expect(patient.getByText("Tonsils enlarged")).toHaveCount(0);

  // The desk sees the follow-up as not booked yet, with no clinical content.
  await management.goto(`/${slug}/desk/follow-ups`);
  await expect(management.getByTestId("follow-up")).toContainText("Sana Khan");
  await expect(management.getByTestId("follow-up")).toContainText("Not booked");
  await expect(management.getByText("tonsillitis")).toHaveCount(0);
});
