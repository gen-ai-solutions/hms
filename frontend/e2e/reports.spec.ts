import { expect, test } from "@playwright/test";
import { bookableDoctor, hospitalWithManagement, loginAsPlatformOwner, uniquePhone, uniqueSlug } from "./helpers";

test("management sees today's queue, the period's counts and fees, and can download them; the platform owner sees usage", async ({ browser }) => {
  const slug = uniqueSlug("rep");
  const management = await hospitalWithManagement(browser, "Reports Hospital", slug);
  await bookableDoctor(management, slug, "Dr Kamran Shah");

  // One walk-in who pays cash.
  await management.goto(`/${slug}/desk/patients`);
  await management.getByLabel("Full name").fill("Sana Report");
  await management.getByLabel("Phone number").fill(uniquePhone());
  await management.getByLabel("Date of birth").fill("1990-01-10");
  await management.getByLabel("Sex").selectOption("Female");
  await management.getByRole("button", { name: "Register patient" }).click();
  await expect(management.getByRole("heading", { name: "Sana Report" })).toBeVisible();
  await management.locator("#walkInPay").selectOption("Cash");
  await management.getByRole("button", { name: "Add walk-in" }).click();
  await expect(management.getByText("Added. Token 1 for Dr Kamran Shah.")).toBeVisible();

  await management.getByRole("navigation").getByRole("link", { name: "Reports" }).click();
  await expect(management.getByRole("heading", { name: "Reports", level: 1 })).toBeVisible();
  const doctorToday = management.getByTestId("today-doctor").filter({ hasText: "Dr Kamran Shah" });
  await expect(doctorToday).toBeVisible();
  await expect(management.getByTestId("stat").filter({ hasText: "Waiting now" })).toContainText("1");
  await expect(management.getByTestId("report-doctor").filter({ hasText: "Dr Kamran Shah" })).toBeVisible();
  await expect(management.getByText("Fees collected")).toBeVisible();
  // No clinical details in the figures (the page header only says they are never shown).
  await expect(management.locator("table").getByText(/diagnos|prescri|complaint/i)).toHaveCount(0);

  const download = management.waitForEvent("download");
  await management.getByRole("link", { name: "Download CSV" }).click();
  const file = await download;
  expect(file.suggestedFilename()).toMatch(/^appointments-.*\.csv$/);

  // A backwards period is explained, not a crash.
  await management.goto(`/${slug}/reports?from=2026-05-02&to=2026-05-01`);
  await expect(management.getByText("Choose a start date on or before the end date.")).toBeVisible();

  const owner = await (await browser.newContext()).newPage();
  await loginAsPlatformOwner(owner);
  await owner.getByRole("navigation").getByRole("link", { name: "Dashboard" }).click();
  await expect(owner.getByRole("heading", { name: "Platform dashboard" })).toBeVisible();
  const row = owner.getByTestId("platform-hospital").filter({ hasText: "Reports Hospital" });
  await expect(row.first()).toBeVisible();
  await expect(owner.getByText("Sana Report")).toHaveCount(0);
});
