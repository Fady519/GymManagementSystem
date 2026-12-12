import { z } from "zod";
import { PHOTO_MAX_BYTES, PHOTO_TYPES } from "@/features/members/schemas";
import { validationRules, type ValidationText } from "@/lib/validation";

/** Same limit as CommonRules.BioMax in the API. */
export const BIO_MAX = 300;

/**
 * The profile form on /account. The bio boxes are only shown to trainers; for everyone else they
 * stay empty and the API ignores them.
 * `bioMaxMessage` is the translated "at most 300 characters" text.
 */
export function accountProfileSchema(t: ValidationText, bioMaxMessage: string) {
  const bio = z.string().refine((value) => value.trim().length <= BIO_MAX, bioMaxMessage);
  return z.object({
    fullName: validationRules(t).personName,
    bioEn: bio,
    bioAr: bio,
  });
}
export type AccountProfileValues = z.infer<ReturnType<typeof accountProfileSchema>>;

/** The photo problems we can see before uploading (the keys of the Account.photo messages). */
export type PhotoProblem = "photoType" | "photoSize";

/** Same photo rules as the API (checked again there by reading the file's bytes). */
export function photoProblem(file: File): PhotoProblem | null {
  if (!PHOTO_TYPES.includes(file.type)) return "photoType";
  if (file.size > PHOTO_MAX_BYTES) return "photoSize";
  return null;
}

export { PHOTO_TYPES };
