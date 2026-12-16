/**
 * Person-related constants and helpers without any form library, so list and detail pages can use
 * them without pulling zod into their bundle. lib/validation re-exports them for the forms.
 */

/** Same list as HealthRecordDtoValidator.BloodTypes. */
export const BLOOD_TYPES = ["A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-"] as const;

export const GENDERS = ["Male", "Female"] as const;

/** Age in whole years on today's date, from a "yyyy-mm-dd" string. */
export function ageOn(today: Date, isoDate: string): number {
  const [year, month, day] = isoDate.split("-").map(Number);
  let age = today.getFullYear() - year;
  const birthdayPassed =
    today.getMonth() + 1 > month || (today.getMonth() + 1 === month && today.getDate() >= day);
  if (!birthdayPassed) age--;
  return age;
}
