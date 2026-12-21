import { expect, test } from "@playwright/test";
import { firstLogin, hospitalWithManagement, uniquePhone, uniqueSlug } from "./helpers";

test("management sets up a department and a doctor; the doctor asks for time off and the manager approves", async ({ browser }) => {
  const slug = uniqueSlug("setup");
  const management = await hospitalWithManagement(browser, "Setup Test Hospital", slug);

  // A department with Monday and Tuesday morning hours.
  await management.goto(`/${slug}/departments/new`);
  await management.getByLabel("Name", { exact: true }).fill("Cardiology");
  await management.getByRole("button", { name: "Add a period" }).click();
  await management.getByRole("button", { name: "Add a period" }).click();
  await management.getByRole("button", { name: "Add department" }).click();
  await expect(management.getByRole("heading", { name: "Cardiology" })).toBeVisible();

  // A manager, assigned to run it.
  await management.goto(`/${slug}/staff/new`);
  const managerPhone = uniquePhone();
  await management.getByLabel("Name").fill("Bilal Desk");
  await management.getByLabel("Phone number").fill(managerPhone);
  await management.getByLabel("Role").selectOption("Manager");
  await management.getByRole("button", { name: "Create account" }).click();
  const managerTemp = (await management.getByTestId("temporary-password").textContent())!.trim();
  await management.goto(`/${slug}/departments`);
  await management.getByRole("link", { name: "Cardiology" }).click();
  await management.getByLabel("Bilal Desk").check();
  await management.getByRole("button", { name: "Save" }).last().click();
  await expect(management.getByText("Saved.").last()).toBeVisible();

  // A doctor with a new account.
  await management.goto(`/${slug}/doctors/new`);
  const doctorPhone = uniquePhone();
  await management.getByLabel("Name", { exact: true }).fill("Dr Imran Qureshi");
  await management.getByLabel("Phone number").fill(doctorPhone);
  await management.getByLabel("Specialty").fill("Cardiology");
  await management.getByLabel("PMDC registration number").fill(`${Math.floor(Math.random() * 90000) + 10000}-P`);
  await management.getByLabel("Consultation fee (PKR)").fill("2500");
  await management.getByRole("button", { name: "Add doctor" }).click();
  await expect(management.getByText("Doctor added.")).toBeVisible();
  const doctorTemp = (await management.getByTestId("temporary-password").textContent())!.trim();

  // The manager sets the doctor's Monday session (inside the department's 09:00-13:00).
  const manager = await (await browser.newContext()).newPage();
  await firstLogin(manager, slug, managerPhone, managerTemp);
  await manager.getByRole("link", { name: "Doctors" }).click();
  await manager.getByRole("link", { name: "Dr Imran Qureshi" }).click();
  await manager.getByRole("button", { name: "Add a period" }).click();
  await manager.getByLabel("To", { exact: true }).fill("12:00");
  await manager.getByRole("button", { name: "Save schedule" }).click();
  await expect(manager.getByText("Schedule saved.")).toBeVisible();

  // The doctor sees the schedule and asks for a day off.
  const doctor = await (await browser.newContext()).newPage();
  await firstLogin(doctor, slug, doctorPhone, doctorTemp);
  await doctor.getByRole("navigation").getByRole("link", { name: "My schedule" }).click();
  await expect(doctor.getByText("09:00–12:00")).toBeVisible();
  const day = new Date(Date.now() + 14 * 86_400_000).toISOString().slice(0, 10);
  await doctor.getByLabel("First day").fill(day);
  await doctor.getByLabel("Last day").fill(day);
  await doctor.getByLabel("Reason (optional)").fill("Family wedding");
  await doctor.getByRole("button", { name: "Request time off" }).click();
  await expect(doctor.getByText("Family wedding")).toBeVisible();

  // The manager approves it.
  await manager.getByRole("link", { name: "Time off" }).click();
  await expect(manager.getByText("Family wedding")).toBeVisible();
  await manager.getByRole("button", { name: "Approve" }).click();
  await expect(manager.getByText("Approved")).toBeVisible();

  // Patients see the doctor on the hospital's page.
  const visitor = await (await browser.newContext()).newPage();
  await visitor.goto(`/${slug}`);
  await expect(visitor.getByText("Dr Imran Qureshi")).toBeVisible();
});
