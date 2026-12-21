import { expect, test } from "@playwright/test";
import { bookableDoctor, firstLogin, hospitalWithManagement, uniquePhone, uniqueSlug } from "./helpers";

test("walk-ins get tokens in arrival order, the doctor calls them, and the waiting room shows the number", async ({ browser }) => {
  const slug = uniqueSlug("clinic");
  const management = await hospitalWithManagement(browser, "Clinic Day Hospital", slug);
  const doctorLogin = await bookableDoctor(management, slug, "Dr Hamid Raza");

  // Two patients walk in. The desk registers each and adds them to today's queue.
  const addWalkIn = async (name: string, pay: string) => {
    await management.goto(`/${slug}/desk/patients`);
    await management.getByLabel("Full name").fill(name);
    await management.getByLabel("Phone number").fill(uniquePhone());
    await management.getByLabel("Date of birth").fill("1975-08-14");
    await management.getByLabel("Sex").selectOption("Male");
    await management.getByRole("button", { name: "Register patient" }).click();
    await expect(management.getByRole("heading", { name })).toBeVisible();
    await management.getByLabel("Reason for the visit (optional)").fill("Fever");
    await management.locator("#walkInPay").selectOption(pay);
    await management.getByRole("button", { name: "Add walk-in" }).click();
  };
  await addWalkIn("Rashid Mahmood", "Cash");
  await expect(management.getByText("Added. Token 1 for Dr Hamid Raza.")).toBeVisible();
  await addWalkIn("Bilal Ahmed", "");
  await expect(management.getByText("Added. Token 2 for Dr Hamid Raza.")).toBeVisible();

  await management.getByRole("link", { name: "Queues", exact: true }).click();
  await expect(management.getByTestId("queue-line")).toHaveCount(2);
  await expect(management.getByTestId("queue-line").first()).toContainText("Rashid Mahmood");

  // The doctor calls the first token, finishes, and calls the next.
  const doctor = await (await browser.newContext()).newPage();
  await firstLogin(doctor, slug, doctorLogin.phone, doctorLogin.temporary);
  await doctor.getByRole("navigation").getByRole("link", { name: "My day" }).click();
  await doctor.getByRole("button", { name: "Call next patient" }).click();
  await expect(doctor.getByTestId("now-seeing")).toContainText("Token 1 · Rashid Mahmood");
  await doctor.getByRole("button", { name: "Finish consultation" }).click();
  await expect(doctor.getByTestId("now-seeing")).toContainText("Nobody");
  await doctor.getByRole("button", { name: "Call next patient" }).click();
  await expect(doctor.getByTestId("now-seeing")).toContainText("Token 2 · Bilal Ahmed");

  // The waiting-room screen needs no login and shows numbers, not names.
  const screen = await (await browser.newContext()).newPage();
  await screen.goto(`/${slug}/queue-board`);
  await expect(screen.getByTestId("board-doctor")).toContainText("Dr Hamid Raza");
  await expect(screen.getByTestId("board-doctor")).toContainText("2");
  await expect(screen.getByText("Bilal Ahmed")).toHaveCount(0);

  // Bilal pays at the desk afterwards.
  await management.getByRole("navigation").getByRole("link", { name: "Front desk" }).click();
  const row = management.getByRole("row", { name: /Bilal Ahmed/ });
  await row.getByLabel("Method").selectOption("Card");
  await row.getByRole("button", { name: "Take payment" }).click();
  await expect(management.getByRole("row", { name: /Bilal Ahmed/ })).toContainText("RCT-000002");
});
