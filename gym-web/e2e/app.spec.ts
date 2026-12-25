import { expect, test, type Page } from "@playwright/test";
import { DEMO, logIn } from "./helpers";

// The API allows 10 logins per minute per IP, so each role logs in once and its tests share the tab.
test.describe("admin", () => {
  test.describe.configure({ mode: "serial" });
  let page: Page;

  test.beforeAll(async ({ browser }) => {
    page = await browser.newPage();
    await logIn(page, DEMO.admin);
  });

  test.afterAll(async () => {
    await page.close();
  });

  test("members list loads real rows from the API", async () => {
    await page.goto("/en/dashboard/members");
    await expect(page.getByRole("heading", { name: "Members", level: 1 })).toBeVisible();
    await expect(page.locator("tbody tr").first()).toBeVisible();
  });

  test("add-member wizard blocks an empty form with field errors", async () => {
    await page.goto("/en/dashboard/members/new");
    await expect(page.getByRole("heading", { name: "Add a member" })).toBeVisible();
    await page.getByRole("button", { name: "Continue" }).click();
    // Nothing is sent to the API: the required fields are flagged instead.
    await expect(page.locator('[aria-invalid="true"]').first()).toBeVisible();
    await expect(page).toHaveURL(/\/members\/new$/);
  });

  test("the gym's money is the owner's: reports and the payments log send staff back", async () => {
    for (const path of ["/en/dashboard/reports", "/en/dashboard/payments"]) {
      await page.goto(path);
      await expect(page).toHaveURL(/\/dashboard$/);
    }
    // No revenue on the staff dashboard, and no money links in the menu.
    await expect(page.getByText("Revenue this month")).toHaveCount(0);
    await expect(page.locator('a[href$="/dashboard/reports"]')).toHaveCount(0);
  });

  test("staff can open the expenses form", async () => {
    await page.goto("/en/dashboard/expenses");
    await expect(page.getByRole("heading", { name: "Expenses", level: 1 })).toBeVisible();
    await page.getByRole("button", { name: "Add expense" }).first().click();
    await expect(page.getByRole("heading", { name: "Add an expense" })).toBeVisible();
  });

  test("payment requests inbox lists the requests waiting for review", async () => {
    await page.goto("/en/dashboard/payment-requests");
    await expect(page.getByRole("heading", { name: "Payment requests", level: 1 })).toBeVisible();
    await expect(page.getByRole("tab", { name: /Pending review/ })).toBeVisible();
    await expect(page.locator("tbody tr").first()).toBeVisible();
  });

  test("payment settings section loads", async () => {
    await page.goto("/en/dashboard/settings?section=payments");
    await expect(page.getByRole("tab", { name: /Payments/ })).toHaveAttribute(
      "aria-selected",
      "true",
    );
  });
});

/** The QA gym owner (the Super admin account of the test environment, see role-access.spec.ts). */
const OWNER = { email: "superadmin@qa.local", password: "QaSuper@2026" };

test.describe("gym owner", () => {
  test.describe.configure({ mode: "serial" });
  let page: Page;

  test.beforeAll(async ({ browser }) => {
    page = await browser.newPage();
    await logIn(page, OWNER.email, OWNER.password);
  });

  test.afterAll(async () => {
    await page.close();
  });

  test("reports page shows this month's money in, out and the profit, with an Excel export", async () => {
    await page.goto("/en/dashboard/reports");
    await expect(page.getByRole("heading", { name: "Reports", level: 1 })).toBeVisible();
    await expect(page.getByText("Net revenue").first()).toBeVisible();
    await expect(page.getByText("Net profit").first()).toBeVisible();
    await expect(page.getByRole("button", { name: /Export to Excel/ })).toBeVisible();
  });

  test("a payment receipt opens from the payments list", async () => {
    await page.goto("/en/dashboard/payments");
    // Each row's actions exist twice (table on wide screens, card on phones): take the visible one.
    const receipt = page.locator('a[href*="/receipt"]').filter({ visible: true }).first();
    await expect(receipt).toBeVisible();
    await receipt.click();
    await expect(page).toHaveURL(/\/dashboard\/payments\/\d+\/receipt$/);
    await expect(page.getByRole("button", { name: "Print receipt" })).toBeVisible();
  });

  test("the expenses page shows the totals", async () => {
    await page.goto("/en/dashboard/expenses");
    await expect(page.getByText("Total spent")).toBeVisible();
    await expect(page.getByText("Where the money went")).toBeVisible();
  });
});

test.describe("member", () => {
  test("can open the class booking page and a printable membership card", async ({ page }) => {
    await logIn(page, DEMO.member);
    await page.goto("/en/me/classes");
    await expect(page).toHaveTitle(/Book a class/);
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();

    await page.goto("/en/me/qr/card");
    await expect(page.getByRole("button", { name: "Print card" })).toBeVisible();

    // Self-service payment: the plans and the gym's payment details come from the API.
    await page.goto("/en/me/pay");
    await expect(page.getByRole("heading", { name: "Pay for a plan", level: 1 })).toBeVisible();
    await page.goto("/en/me/payment-requests");
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
  });
});
