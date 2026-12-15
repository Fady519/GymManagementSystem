import { expect, test, type Browser, type Page, type TestInfo } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

/**
 * Paying for a plan from the member area (/me/pay):
 *   - one membership at a time: a member whose membership is still running sees a note instead of
 *     the plan picker (the demo member, Omar Hassan, has a running membership in the demo data);
 *   - a new member sends an InstaPay request, an admin approves it in /dashboard/payment-requests
 *     (in a second browser context, as on another computer), and the member then has an active
 *     membership without doing anything else.
 *
 * The second test CREATES a member (unique email/phone per run), so run it against a demo database
 * with the InstaPay method switched on in the gym's payment settings (the demo data does that).
 * It logs in a few times: the API allows 10 auth requests per minute per IP by default, so start the
 * API with a higher limit and SMTP off, as e2e/session.spec.ts says, e.g.
 *   $env:RateLimiting__AuthPermitLimit="1000"; $env:Smtp__Enabled="false"; dotnet run --project GymManagementAPI
 */

/** A unique suffix per run, so emails and phones never collide with earlier runs. */
function unique() {
  const n = Date.now() % 100_000_000; // 8 digits
  // Names may only contain letters, so the name suffix spells the digits as letters (0 -> a, 1 -> b...).
  const letters = [...n.toString()].map((d) => String.fromCharCode(97 + Number(d))).join("");
  return { id: letters, phone: `010${n.toString().padStart(8, "0")}` };
}

/** Registers a new member through the website; the app then opens /me as that member. */
async function registerMember(page: Page, name: string, email: string, phone: string) {
  await page.goto("/en/register");
  await page.locator("#name").fill(name);
  await page.locator("#email").fill(email);
  await page.locator("#phone").fill(phone);
  await page.locator("#dateOfBirth").fill("1997-07-21");
  await page.getByText("Male", { exact: true }).click();
  await page.locator("#password").fill("Payer@Pass2026");
  await page.locator("#confirmPassword").fill("Payer@Pass2026");
  await page.getByRole("button", { name: "Create account" }).click();
  await expect(page).toHaveURL(/\/me$/);
}

/** A second, separate browser session (its own cookies), like the reception computer. */
async function otherSession(browser: Browser, testInfo: TestInfo) {
  const { baseURL, ignoreHTTPSErrors } = testInfo.project.use;
  const context = await browser.newContext({ baseURL, ignoreHTTPSErrors });
  return { context, page: await context.newPage() };
}

test.describe("paying for a plan", () => {
  test("a member with a running membership sees the one-membership note instead of the plans", async ({
    page,
  }) => {
    await logIn(page, DEMO.member);
    await page.goto("/en/me/pay");

    const note = page.getByRole("alert").filter({ hasText: "You already have a membership" });
    await expect(note).toBeVisible();
    // The end date of the current membership, e.g. "...ends on 25 Dec 2026; you can pay...".
    await expect(note).toContainText(/ends on \d{1,2} \w+ \d{4}/);
    await expect(note.getByRole("link", { name: "Back to my membership" })).toHaveAttribute(
      "href",
      /\/me$/,
    );
    // No plan picker and no way to pay.
    await expect(page.getByRole("radiogroup")).toHaveCount(0);
    await expect(page.getByText("1. Choose a plan")).toHaveCount(0);
  });

  test("a new member sends an InstaPay request, the admin approves it, the membership is active", async ({
    page,
    browser,
  }, testInfo) => {
    const { id, phone } = unique();
    const name = `Payer Member ${id}`;
    const reference = `IP-E2E-${id}`;
    await registerMember(page, name, `payer.${id}@e2e.gym`, phone);

    // 1. The member picks the first plan, InstaPay, and sends the transfer number.
    await page.goto("/en/me/pay");
    const plans = page.getByRole("radiogroup", { name: "1. Choose a plan" });
    const plan = plans.getByRole("radio").first();
    await plan.click();
    await expect(plan).toHaveAttribute("aria-checked", "true");
    // The plan button reads "<name> EGP <price> <duration>": keep the name for the checks below.
    const planName = (await plan.locator("span.font-semibold").innerText()).trim();

    await page
      .getByRole("radiogroup", { name: "2. Choose how to pay" })
      .getByRole("radio", { name: "InstaPay" })
      .click();
    await page.locator("#pay-reference").fill(reference);
    await page.getByRole("button", { name: /^I've transferred/ }).click();

    await expect(page).toHaveURL(/\/me\/payment-requests$/);
    const request = page.getByRole("row").filter({ hasText: reference });
    await expect(request).toContainText(planName);
    await expect(request).toContainText("Pending review");

    // 2. The admin approves it from the inbox, in another browser session.
    const admin = await otherSession(browser, testInfo);
    try {
      await logIn(admin.page, DEMO.admin);
      await admin.page.goto("/en/dashboard/payment-requests");
      await admin.page.getByPlaceholder("Search by member name, phone or reference").fill(reference);
      const row = admin.page.getByRole("row").filter({ hasText: name });
      await expect(row).toHaveCount(1);
      await row.getByRole("button", { name: "Review" }).click();

      const sheet = admin.page.getByRole("dialog");
      await expect(sheet).toContainText(reference);
      await sheet.getByRole("button", { name: /^Approve and activate/ }).click();
      await expect(admin.page.getByText("Payment approved")).toBeVisible();
    } finally {
      await admin.context.close();
    }

    // 3. The member now has an active membership of that plan...
    await page.goto("/en/me");
    // The membership card is the innermost box around the "time used" bar.
    const card = page
      .locator("div")
      .filter({ has: page.getByRole("progressbar", { name: "Membership time used" }) })
      .last();
    await expect(card).toContainText(planName);
    await expect(card).toContainText("Active");

    // ...the request shows as approved...
    await page.goto("/en/me/payment-requests");
    await expect(page.getByRole("row").filter({ hasText: reference })).toContainText("Approved");

    // ...and a second plan can't be paid for while this one runs.
    await page.goto("/en/me/pay");
    await expect(
      page.getByRole("alert").filter({ hasText: "You already have a membership" }),
    ).toBeVisible();
  });
});
