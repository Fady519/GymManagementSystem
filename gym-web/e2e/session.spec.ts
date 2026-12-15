import { expect, test, type Page } from "@playwright/test";
import { DEMO } from "./helpers";

/**
 * Switching users in ONE browser (bugs reported by the gym owner):
 *   - an admin creates a member, then opens the invite link in the same browser: the app used to
 *     keep the admin's session and open the admin dashboard instead of the new member's area;
 *   - "Create account" sometimes opened the admin dashboard (old session/refresh racing the new one).
 *
 * These tests CREATE members (unique email/phone per run), so run them against a demo database.
 * They log in several times: the API allows 10 auth requests per minute per IP by default, so start
 * the API with a higher limit, e.g.  $env:RateLimiting__AuthPermitLimit="1000"  (see playwright.config.ts).
 * The invite test needs SMTP off (Smtp__Enabled=false, the default locally): the API then returns
 * the invite link and the wizard shows it in a dialog, which is where we read it.
 */

/** A unique suffix per run, so emails and phones never collide with earlier runs. */
function unique() {
  const n = Date.now() % 100_000_000; // 8 digits
  // Names may only contain letters, so the name suffix spells the digits as letters (0 -> a, 1 -> b...).
  const letters = [...n.toString()].map((d) => String.fromCharCode(97 + Number(d))).join("");
  return { id: letters, phone: `010${n.toString().padStart(8, "0")}` };
}

/** Logs in through the form and returns the signed-in user's name (from the API answer). */
async function logIn(page: Page, email: string, password: string = DEMO.password) {
  await page.goto("/en/login");
  await page.locator("#email").fill(email);
  await page.locator("#password").fill(password);
  const response = page.waitForResponse((r) => r.url().endsWith("/api/auth/login"));
  await page.getByRole("button", { name: "Log in", exact: true }).click();
  const body = (await (await response).json()) as { user: { fullName: string } };
  await expect(page).not.toHaveURL(/\/login/);
  return body.user.fullName;
}

/** The account button in the top bar shows the signed-in user's name. */
function accountButton(page: Page) {
  return page
    .locator("header")
    .filter({ visible: true })
    .getByRole("button", { name: "Open account menu" });
}

async function logOut(page: Page) {
  await accountButton(page).click();
  await page.getByRole("menuitem", { name: "Log out" }).click();
  await expect(page).toHaveURL(/\/login$/);
}

/** Fills the first step of the "Add a member" wizard and walks to the account step. */
async function fillMemberWizard(page: Page, name: string, email: string, phone: string) {
  await page.goto("/en/dashboard/members/new");
  await page.locator("#member-name").fill(name);
  await page.locator("#member-email").fill(email);
  await page.locator("#member-phone").fill(phone);
  await page.locator("#member-dob").fill("1995-05-20");
  await page.getByText("Male", { exact: true }).click();
  // Personal -> address -> health -> photo -> account (the optional ones are skipped).
  const next = page.locator("form button[type=submit]");
  for (let step = 0; step < 4; step++) await next.click();
  await expect(page.getByText("How should they get their password?")).toBeVisible();
}

test.describe("switching users in one browser", () => {
  test("admin adds a member, opens the invite link in the same browser and lands on /me as the member", async ({
    page,
  }) => {
    const { id, phone } = unique();
    const name = `Invite Member ${id}`;
    const email = `invite.${id}@e2e.gym`;
    const adminName = await logIn(page, DEMO.admin);

    await fillMemberWizard(page, name, email, phone);
    await page.getByText("Email an invite link").click();
    await page.getByRole("button", { name: "Add member" }).click();

    // SMTP is off: the dialog shows the link to share by hand.
    const linkInput = page.locator("#invite-link");
    await expect(linkInput).toBeVisible();
    const link = new URL(await linkInput.inputValue());
    expect(link.pathname).toMatch(/\/set-password$/);

    // Same page, same cookies: the admin is still signed in.
    await page.goto(`/en${link.pathname}${link.search}`);
    // The name is wrapped in invisible bidi-isolation marks, so match around them.
    await expect(
      page.getByRole("status").filter({ hasText: "You were signed out of" }),
    ).toContainText(adminName);
    await expect(page.getByText(email)).toBeVisible();
    await page.locator("#password").fill("Member@Pass2026");
    await page.locator("#confirmPassword").fill("Member@Pass2026");
    await page.getByRole("button", { name: "Activate account" }).click();

    await expect(page).toHaveURL(/\/me$/);
    await expect(accountButton(page)).toContainText(name);
    await expect(accountButton(page)).not.toContainText(adminName);

    // A reload restores the MEMBER's session (the refresh cookie is the member's, not the admin's).
    await page.reload();
    await expect(page).toHaveURL(/\/me$/);
    await expect(accountButton(page)).toContainText(name);
  });

  test("a temporary password set by the admin sends the member to /account first", async ({
    page,
  }) => {
    const { id, phone } = unique();
    const name = `Temp Member ${id}`;
    const email = `temp.${id}@e2e.gym`;
    const password = "Temp@Pass2026";
    await logIn(page, DEMO.admin);

    await fillMemberWizard(page, name, email, phone);
    await page.getByText("Set a temporary password instead").click();
    await page.locator("#member-temp-password").fill(password);
    await page.getByRole("button", { name: "Add member" }).click();
    await expect(page).toHaveURL(/\/dashboard\/members\/\d+$/);

    await logOut(page);
    await logIn(page, email, password);
    await expect(page).toHaveURL(/\/account$/);
    await expect(accountButton(page)).toContainText(name);
  });

  test("an admin opening /register is asked to sign out first, then the new member lands on /me", async ({
    page,
  }) => {
    const { id, phone } = unique();
    const name = `Register Member ${id}`;
    const adminName = await logIn(page, DEMO.admin);

    await page.goto("/en/register");
    const step = page.getByTestId("signed-in-step");
    await expect(step).toBeVisible();
    await expect(step).toContainText(`You're signed in as`);
    await expect(step).toContainText(adminName);
    await expect(step.getByRole("link", { name: "Go to my account" })).toHaveAttribute(
      "href",
      /\/dashboard$/,
    );
    await step.getByRole("button", { name: "Sign out and continue" }).click();

    await page.locator("#name").fill(name);
    await page.locator("#email").fill(`register.${id}@e2e.gym`);
    await page.locator("#phone").fill(phone);
    await page.locator("#dateOfBirth").fill("1998-03-14");
    await page.getByText("Female", { exact: true }).click();
    await page.locator("#password").fill("Register@Pass2026");
    await page.locator("#confirmPassword").fill("Register@Pass2026");
    await page.getByRole("button", { name: "Create account" }).click();

    await expect(page).toHaveURL(/\/me$/);
    await expect(accountButton(page)).toContainText(name);
    await expect(accountButton(page)).not.toContainText(adminName);
  });

  test("admin -> member -> trainer in one browser never shows the previous user", async ({
    page,
  }) => {
    const adminName = await logIn(page, DEMO.admin);
    await expect(page).toHaveURL(/\/dashboard$/);
    await expect(accountButton(page)).toContainText(adminName);
    await logOut(page);

    const memberName = await logIn(page, DEMO.member);
    await expect(page).toHaveURL(/\/me$/);
    await expect(accountButton(page)).toContainText(memberName);
    await expect(accountButton(page)).not.toContainText(adminName);
    // The member's own profile, not data cached for the admin.
    await page.goto("/en/me/profile");
    await expect(page.getByText(DEMO.member).first()).toBeVisible();
    // The admin area is closed to them.
    await page.goto("/en/dashboard");
    await expect(page).toHaveURL(/\/me$/);
    await logOut(page);

    const trainerName = await logIn(page, DEMO.trainer);
    await expect(page).toHaveURL(/\/trainer$/);
    await expect(accountButton(page)).toContainText(trainerName);
    await expect(accountButton(page)).not.toContainText(memberName);
  });
});
