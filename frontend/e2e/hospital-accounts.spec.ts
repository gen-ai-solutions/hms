import { expect, test } from "@playwright/test";
import { GOOD_PASSWORD, createHospital, firstLogin, loginAsPlatformOwner, uniquePhone, uniqueSlug } from "./helpers";

test("a hospital gets management, management adds a doctor, a patient signs up", async ({ page, browser }) => {
  const slug = uniqueSlug("acc");
  await loginAsPlatformOwner(page);
  await createHospital(page, "Accounts Test Hospital", slug);

  // Platform owner gives the hospital its first management account.
  const managementPhone = uniquePhone();
  await page.getByLabel("Name", { exact: true }).last().fill("Mona Management");
  await page.getByLabel("Phone number").last().fill(managementPhone);
  await page.getByRole("button", { name: "Add management account" }).click();
  const managementTemp = (await page.getByTestId("temporary-password").textContent())!.trim();
  expect(managementTemp).toMatch(/^[a-z]+-\d{4}-[a-z]+$/);

  // Management's first login forces a new password, then lands on their home.
  const management = await (await browser.newContext()).newPage();
  await firstLogin(management, slug, managementPhone, managementTemp);
  await expect(management.getByRole("link", { name: "Staff", exact: true })).toBeVisible();

  // Management adds a doctor.
  await management.goto(`/${slug}/staff/new`);
  const doctorPhone = uniquePhone();
  await management.getByLabel("Name").fill("Dr Sara Ahmed");
  await management.getByLabel("Phone number").fill(doctorPhone);
  await management.getByLabel("Role").selectOption("Doctor");
  await management.getByRole("button", { name: "Create account" }).click();
  const doctorTemp = (await management.getByTestId("temporary-password").textContent())!.trim();
  await management.goto(`/${slug}/staff?role=Doctor`);
  await expect(management.getByRole("link", { name: "Dr Sara Ahmed" })).toBeVisible();

  // The doctor signs in and sees the doctor's home, without the staff screens.
  const doctor = await (await browser.newContext()).newPage();
  await firstLogin(doctor, slug, doctorPhone, doctorTemp);
  await expect(doctor.getByText("Your patient queue for today, in the order patients arrived.")).toBeVisible();
  await expect(doctor.getByRole("link", { name: "Staff", exact: true })).toHaveCount(0);
  await doctor.goto(`/${slug}/staff`);
  await expect(doctor).toHaveURL(new RegExp(`/${slug}/home$`));

  // A patient signs up from the public page and records an allergy.
  const patient = await (await browser.newContext()).newPage();
  await patient.goto(`/${slug}`);
  await patient.getByRole("link", { name: "Create a patient account" }).click();
  await patient.getByLabel("Full name").fill("Ali Raza");
  await patient.getByLabel("Phone number").fill(uniquePhone());
  await patient.getByLabel("Date of birth").fill("1985-03-02");
  await patient.getByLabel("Sex").selectOption("Male");
  await patient.getByLabel("Choose a password").fill(GOOD_PASSWORD);
  await patient.getByRole("button", { name: "Create account" }).click();
  await expect(patient.getByRole("heading", { name: "Welcome, Ali Raza" })).toBeVisible();

  await patient.getByRole("link", { name: "View my records" }).click();
  await expect(patient.getByText("MRN-000001")).toBeVisible();
  await patient.getByRole("link", { name: "Edit details" }).click();
  await patient.getByRole("checkbox", { name: "Penicillins (e.g. amoxicillin)" }).check();
  await patient.getByLabel("Severity: Penicillins (e.g. amoxicillin)").selectOption("Severe");
  await patient.getByRole("button", { name: "Save" }).click();
  await expect(patient.getByText("Details saved.")).toBeVisible();

  // Adding a family member gives them their own record number.
  await patient.goto(`/${slug}/records/new`);
  await patient.getByLabel("Full name").fill("Zain Raza");
  await patient.getByLabel("Date of birth").fill("2019-08-01");
  await patient.getByLabel("Sex").selectOption("Male");
  await patient.getByRole("button", { name: "Add a family member" }).click();
  await expect(patient.getByText("Family member added.")).toBeVisible();
  await expect(patient.getByText("MRN-000002")).toBeVisible();

  // Management sees all of this in the audit log.
  await management.goto(`/${slug}/audit?action=Update`);
  await expect(management.getByText("Ali Raza").first()).toBeVisible();
});

test("forgotten password page always answers the same way", async ({ page, browser }) => {
  const slug = uniqueSlug("fp");
  const owner = await (await browser.newContext()).newPage();
  await loginAsPlatformOwner(owner);
  await createHospital(owner, "Forgot Test Hospital", slug);

  await page.goto(`/${slug}/forgot-password`);
  await page.getByLabel("Phone number").fill(uniquePhone());
  await page.getByRole("button", { name: "Send code" }).click();
  await expect(page.getByText("If this number has an account, a code is on its way.")).toBeVisible();
  await expect(page.getByLabel("6-digit code")).toBeVisible();
});

test("a session from one hospital does not open another", async ({ page, browser }) => {
  const first = uniqueSlug("one");
  const second = uniqueSlug("two");
  const owner = await (await browser.newContext()).newPage();
  await loginAsPlatformOwner(owner);
  await createHospital(owner, "First Hospital", first);
  await createHospital(owner, "Second Hospital", second);

  await page.goto(`/${first}/register`);
  await page.getByLabel("Full name").fill("Sana Khan");
  await page.getByLabel("Phone number").fill(uniquePhone());
  await page.getByLabel("Date of birth").fill("1992-11-20");
  await page.getByLabel("Sex").selectOption("Female");
  await page.getByLabel("Choose a password").fill(GOOD_PASSWORD);
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page.getByRole("heading", { name: "Welcome, Sana Khan" })).toBeVisible();

  await page.goto(`/${second}/home`);
  await expect(page).toHaveURL(new RegExp(`/${second}/login$`));
});
