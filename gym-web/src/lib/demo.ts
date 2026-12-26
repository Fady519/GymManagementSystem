/**
 * The public demo (the website on the CV). The API enforces read-only for the demo logins
 * (DemoMode:Enabled); the website only explains it.
 */

/** The demo logins all use this email domain. */
export const DEMO_EMAIL_DOMAIN = "@demo.gym";

/** The API's answer to any change made with a demo login. */
export const DEMO_READ_ONLY_CODE = "Demo.ReadOnly";

export function isDemoEmail(email: string | null | undefined): boolean {
  return Boolean(email?.toLowerCase().endsWith(DEMO_EMAIL_DOMAIN));
}

/**
 * NEXT_PUBLIC_DEMO_MODE=true (Vercel, the demo only): the login page offers one-click demo logins.
 * NEXT_PUBLIC_DEMO_PASSWORD is the demo logins' public password (shown in the README anyway).
 */
export const demoLogins =
  process.env.NEXT_PUBLIC_DEMO_MODE === "true"
    ? {
        password: process.env.NEXT_PUBLIC_DEMO_PASSWORD ?? "",
        owner: "owner@demo.gym",
        staff: "admin@demo.gym",
      }
    : null;
