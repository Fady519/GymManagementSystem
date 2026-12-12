import { expect, test } from "@playwright/test";

test.describe("public website", () => {
  test("home page renders in English", async ({ page }) => {
    await page.goto("/en");
    await expect(page.locator("html")).toHaveAttribute("lang", "en");
    await expect(page.locator("html")).toHaveAttribute("dir", "ltr");
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    // The title starts with the gym name from the settings (no hard-coded name).
    await expect(page).toHaveTitle(/\S/);
    await expect(
      page.locator("header").getByRole("link", { name: "Programs", exact: true }),
    ).toBeAttached();
  });

  test("home page renders in Arabic, right to left", async ({ page }) => {
    await page.goto("/ar");
    await expect(page.locator("html")).toHaveAttribute("lang", "ar");
    await expect(page.locator("html")).toHaveAttribute("dir", "rtl");
    await expect(page.getByRole("heading", { level: 1 })).toBeVisible();
    await expect(
      page.locator("header").getByRole("link", { name: "البرامج", exact: true }),
    ).toBeAttached();
  });

  test("opening hours list the weekly hours from the settings", async ({ page }) => {
    await page.goto("/en");
    const contact = page.locator("#contact");
    test.skip(
      (await contact.getByText("temporarily unavailable", { exact: false }).count()) > 0,
      "The API isn't reachable, so the contact section shows its fallback.",
    );
    await expect(contact.getByRole("heading", { name: "Opening hours" })).toBeVisible();
    // Up to 7 rows (consecutive days with the same hours are merged), never the old fixed two rows.
    const rows = contact.getByRole("list", { name: "Weekly opening hours" }).getByRole("listitem");
    const count = await rows.count();
    expect(count).toBeGreaterThanOrEqual(1);
    expect(count).toBeLessThanOrEqual(7);
  });

  test("membership cards don't show the old generic perks", async ({ page }) => {
    await page.goto("/en");
    const plans = page.locator("#memberships");
    await expect(plans.getByText("Freeze your membership when you travel")).toHaveCount(0);
    await expect(plans.getByText("Fast QR check-in at the door")).toHaveCount(0);
  });

  test("language switcher moves to the Arabic page and remembers it", async ({ page }) => {
    await page.goto("/en");
    await page
      .locator("header")
      .getByRole("button", { name: /العربية/ })
      .click();
    await expect(page).toHaveURL(/\/ar$/);
    await expect(page.locator("html")).toHaveAttribute("dir", "rtl");

    // The choice is saved: opening the bare address again stays in Arabic.
    await page.goto("/");
    await expect(page).toHaveURL(/\/ar$/);
  });

  test("unknown address shows the translated 404 page", async ({ page }) => {
    const response = await page.goto("/en/this-page-does-not-exist");
    expect(response?.status()).toBe(404);
    await expect(page.getByRole("heading", { name: "We couldn't find that page" })).toBeVisible();
    await expect(page.getByRole("link", { name: "Go to the home page" })).toBeVisible();
  });
});
