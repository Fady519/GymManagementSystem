/**
 * The public demo (the live demo of this project). The API enforces read-only for the demo logins
 * (DemoMode:Enabled); the website only explains it.
 */

/** The demo logins all use this email domain. */
export const DEMO_EMAIL_DOMAIN = "@demo.gym";

/** The API's answer to any change made with a demo login. */
export const DEMO_READ_ONLY_CODE = "Demo.ReadOnly";

export function isDemoEmail(email: string | null | undefined): boolean {
  return Boolean(email?.toLowerCase().endsWith(DEMO_EMAIL_DOMAIN));
}
