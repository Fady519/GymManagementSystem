import type { useTranslations } from "next-intl";
import { z } from "zod";
import { isGoogleMapsEmbed, MAP_EMBED_URL_MAX } from "@/features/public-site/map-embed";
import { isHexColor } from "@/lib/brand-color";
import { EMAIL_MAX, validationRules, type ValidationText } from "@/lib/validation";
import type {
  BusinessRulesDto,
  DayOfWeek,
  GymSettingsResponse,
  UpdateGymSettingsRequest,
  UpdateOpeningHoursRequest,
} from "@/types";

type ErrorText = ReturnType<typeof useTranslations<"GymSettings.errors">>;

// Same limits and rules as GymSettingsRules / the settings validators in the API (GymSettingsValidators.cs).
export const GYM_NAME_MAX = 100;
export const ADDRESS_MAX = 200;
export const MAP_URL_MAX = 500;
export const SOCIAL_URL_MAX = 300;
export const TAGLINE_MAX = 120;
export const HERO_TITLE_MAX = 120;
export const HERO_SUBTITLE_MAX = 300;
export const ABOUT_MAX = 1000;
export const SPECIAL_LABEL_MAX = 60;
export const MAX_SPECIAL_HOURS = 30;
/** A special-hours period covers at most this many days (first and last day included). */
export const MAX_SPECIAL_RANGE_DAYS = 62;
const PHONE_PATTERN = /^[0-9+\- ]{7,20}$/;

/** The week as the gym (and the API) orders it: Saturday first. */
export const WEEK_DAYS: readonly DayOfWeek[] = [
  "Saturday",
  "Sunday",
  "Monday",
  "Tuesday",
  "Wednesday",
  "Thursday",
  "Friday",
];

/** The ranges BusinessRulesDtoValidator accepts. */
export const RULE_LIMITS = {
  maxSessionCapacity: { min: 1, max: 25 },
  minSessionMinutes: { min: 5, max: 240 },
  maxSessionMinutes: { min: 30, max: 720 },
  cancellationDeadlineHours: { min: 0, max: 72 },
  minFreezeDays: { min: 1, max: 30 },
  maxFreezeDays: { min: 1, max: 90 },
  maxTotalFreezeDays: { min: 1, max: 180 },
  expiryReminderDays: { min: 0, max: 30 },
  maxStartDelayDays: { min: 0, max: 365 },
} as const satisfies Record<keyof BusinessRulesDto, { min: number; max: number }>;

export const RULE_FIELDS = Object.keys(RULE_LIMITS) as (keyof BusinessRulesDto)[];

const isHttpsUrl = (value: string) => {
  try {
    return new URL(value).protocol === "https:";
  } catch {
    return false;
  }
};

/** "06:00:00" -> "06:00" for <input type="time">. */
const hhmm = (time: string | null) => (time ? time.slice(0, 5) : "");
/** "06:00" -> "06:00:00" for the API. */
const withSeconds = (time: string) => `${time}:00`;
/** Trimmed text, or null when empty (the API stores empty optional texts as null). */
const orNull = (value: string) => value.trim() || null;

/** Days from one "yyyy-MM-dd" to another (0 when they are the same day). */
export function daysBetween(start: string, end: string): number {
  const toDay = (date: string) => {
    const [y, m, d] = date.split("-").map(Number);
    return Date.UTC(y, m - 1, d) / 86_400_000;
  };
  return Math.round(toDay(end) - toDay(start));
}

// ---------- Identity & contact (+ brand colour) ----------

/**
 * The identity form rules, with messages in the current language (pass the "GymSettings.errors"
 * translator). Values stay strings, as the inputs give them; toGymRequest() converts them for the API.
 */
export function identitySchema(t: ErrorText) {
  const required = (max: number) =>
    z.string().trim().min(1, t("required")).max(max, t("max", { max }));

  const optionalLink = (max: number) =>
    z
      .string()
      .trim()
      .max(max, t("max", { max }))
      .refine((v) => v === "" || isHttpsUrl(v), t("https"));

  return z.object({
    gymName: required(GYM_NAME_MAX),
    phone: z.string().trim().regex(PHONE_PATTERN, t("phone")),
    whatsApp: z
      .string()
      .trim()
      .refine((v) => v === "" || PHONE_PATTERN.test(v), t("phone")),
    email: required(EMAIL_MAX).pipe(z.email(t("email"))),
    // One address, saved exactly as typed (any language); the UI language never changes it.
    address: required(ADDRESS_MAX),
    mapUrl: optionalLink(MAP_URL_MAX),
    // Optional Google Maps embed link: the same check as the API (and the website, before rendering it).
    mapEmbedUrl: z
      .string()
      .trim()
      .max(MAP_EMBED_URL_MAX, t("max", { max: MAP_EMBED_URL_MAX }))
      .refine((v) => v === "" || isGoogleMapsEmbed(v), t("mapEmbed")),
    facebookUrl: optionalLink(SOCIAL_URL_MAX),
    instagramUrl: optionalLink(SOCIAL_URL_MAX),
    // Empty = the default theme colour.
    brandColor: z
      .string()
      .trim()
      .refine((v) => v === "" || isHexColor(v), t("hexColor")),
  });
}

export type IdentityValues = z.infer<ReturnType<typeof identitySchema>>;
export const IDENTITY_FIELDS = [
  "gymName",
  "phone",
  "whatsApp",
  "email",
  "address",
  "mapUrl",
  "mapEmbedUrl",
  "facebookUrl",
  "instagramUrl",
  "brandColor",
] as const satisfies readonly (keyof IdentityValues)[];

export function toIdentityValues(s: GymSettingsResponse): IdentityValues {
  return {
    gymName: s.gymName,
    phone: s.phone,
    whatsApp: s.whatsApp ?? "",
    email: s.email,
    address: s.address,
    mapUrl: s.mapUrl ?? "",
    mapEmbedUrl: s.mapEmbedUrl ?? "",
    facebookUrl: s.facebookUrl ?? "",
    instagramUrl: s.instagramUrl ?? "",
    brandColor: s.brandColor ?? "",
  };
}

// ---------- Website texts ----------

export const WEBSITE_TEXTS = {
  tagline: TAGLINE_MAX,
  heroTitle: HERO_TITLE_MAX,
  heroSubtitle: HERO_SUBTITLE_MAX,
  about: ABOUT_MAX,
} as const;
export type WebsiteText = keyof typeof WEBSITE_TEXTS;

/** The bilingual website texts: all optional, each with the API's max length. */
export function websiteTextsSchema(t: ErrorText) {
  const optional = (max: number) => z.string().trim().max(max, t("max", { max }));
  return z.object({
    taglineEn: optional(TAGLINE_MAX),
    taglineAr: optional(TAGLINE_MAX),
    heroTitleEn: optional(HERO_TITLE_MAX),
    heroTitleAr: optional(HERO_TITLE_MAX),
    heroSubtitleEn: optional(HERO_SUBTITLE_MAX),
    heroSubtitleAr: optional(HERO_SUBTITLE_MAX),
    aboutEn: optional(ABOUT_MAX),
    aboutAr: optional(ABOUT_MAX),
  });
}

export type WebsiteTextsValues = z.infer<ReturnType<typeof websiteTextsSchema>>;
export const WEBSITE_TEXT_FIELDS = [
  "taglineEn",
  "taglineAr",
  "heroTitleEn",
  "heroTitleAr",
  "heroSubtitleEn",
  "heroSubtitleAr",
  "aboutEn",
  "aboutAr",
] as const satisfies readonly (keyof WebsiteTextsValues)[];

export function toWebsiteTextsValues(s: GymSettingsResponse): WebsiteTextsValues {
  return {
    taglineEn: s.taglineEn ?? "",
    taglineAr: s.taglineAr ?? "",
    heroTitleEn: s.heroTitleEn ?? "",
    heroTitleAr: s.heroTitleAr ?? "",
    heroSubtitleEn: s.heroSubtitleEn ?? "",
    heroSubtitleAr: s.heroSubtitleAr ?? "",
    aboutEn: s.aboutEn ?? "",
    aboutAr: s.aboutAr ?? "",
  };
}

/**
 * PUT /api/settings/gym takes identity AND website texts together (every field is required in the
 * request type). Each form changes only its own part, so the other part is sent back as saved.
 */
export function toGymRequest(
  saved: GymSettingsResponse,
  patch: Partial<IdentityValues & WebsiteTextsValues>,
): UpdateGymSettingsRequest {
  const v = { ...toIdentityValues(saved), ...toWebsiteTextsValues(saved), ...patch };
  return {
    gymName: v.gymName.trim(),
    phone: v.phone.trim(),
    whatsApp: orNull(v.whatsApp),
    email: v.email.trim(),
    address: v.address.trim(),
    mapUrl: orNull(v.mapUrl),
    mapEmbedUrl: orNull(v.mapEmbedUrl),
    facebookUrl: orNull(v.facebookUrl),
    instagramUrl: orNull(v.instagramUrl),
    brandColor: orNull(v.brandColor)?.toUpperCase() ?? null,
    taglineEn: orNull(v.taglineEn),
    taglineAr: orNull(v.taglineAr),
    heroTitleEn: orNull(v.heroTitleEn),
    heroTitleAr: orNull(v.heroTitleAr),
    heroSubtitleEn: orNull(v.heroSubtitleEn),
    heroSubtitleAr: orNull(v.heroSubtitleAr),
    aboutEn: orNull(v.aboutEn),
    aboutAr: orNull(v.aboutAr),
  };
}

// ---------- Opening hours + special hours ----------

/**
 * Weekly hours (7 rows, Saturday first) and special-hours periods. Mirrors
 * UpdateOpeningHoursRequestValidator: closing later the same day, last day on or after the first,
 * at most 62 days per period, no overlapping periods, at most 30 periods.
 */
export function hoursSchema(t: ErrorText) {
  const label = z
    .string()
    .trim()
    .max(SPECIAL_LABEL_MAX, t("max", { max: SPECIAL_LABEL_MAX }));

  /** Open days need both times, with closing later the same day. */
  const checkTimes = (
    row: { closed: boolean; opensAt: string; closesAt: string },
    ctx: z.RefinementCtx,
    path: (string | number)[],
  ) => {
    if (row.closed) return;
    if (!row.opensAt)
      ctx.addIssue({ code: "custom", path: [...path, "opensAt"], message: t("time") });
    if (!row.closesAt)
      ctx.addIssue({ code: "custom", path: [...path, "closesAt"], message: t("time") });
    // "HH:mm" strings compare correctly as text ("09:00" < "21:00").
    if (row.opensAt && row.closesAt && row.closesAt <= row.opensAt) {
      ctx.addIssue({
        code: "custom",
        path: [...path, "closesAt"],
        message: t("closeAfterOpen"),
      });
    }
  };

  return z
    .object({
      openingHours: z.array(
        z.object({
          day: z.string(),
          closed: z.boolean(),
          opensAt: z.string(),
          closesAt: z.string(),
        }),
      ),
      specialHours: z
        .array(
          z.object({
            startDate: z.string().min(1, t("date")),
            endDate: z.string().min(1, t("date")),
            labelEn: label,
            labelAr: label,
            closed: z.boolean(),
            opensAt: z.string(),
            closesAt: z.string(),
          }),
        )
        .max(MAX_SPECIAL_HOURS, t("specialMax", { max: MAX_SPECIAL_HOURS })),
    })
    .superRefine((v, ctx) => {
      v.openingHours.forEach((row, i) => checkTimes(row, ctx, ["openingHours", i]));

      v.specialHours.forEach((row, i) => {
        checkTimes(row, ctx, ["specialHours", i]);
        if (!row.startDate || !row.endDate) return;
        const days = daysBetween(row.startDate, row.endDate);
        if (days < 0) {
          ctx.addIssue({
            code: "custom",
            path: ["specialHours", i, "endDate"],
            message: t("endAfterStart"),
          });
        } else if (days >= MAX_SPECIAL_RANGE_DAYS) {
          ctx.addIssue({
            code: "custom",
            path: ["specialHours", i, "endDate"],
            message: t("specialTooLong", { max: MAX_SPECIAL_RANGE_DAYS }),
          });
        }
      });

      // Two periods can't cover the same day: the later one gets the message.
      const valid = v.specialHours
        .map((row, index) => ({ ...row, index }))
        .filter((row) => row.startDate && row.endDate && row.endDate >= row.startDate)
        .sort((a, b) => a.startDate.localeCompare(b.startDate));
      for (let i = 1; i < valid.length; i++) {
        if (valid[i].startDate <= valid[i - 1].endDate) {
          ctx.addIssue({
            code: "custom",
            path: ["specialHours", valid[i].index, "startDate"],
            message: t("specialOverlap"),
          });
        }
      }
    });
}

export type HoursValues = z.infer<ReturnType<typeof hoursSchema>>;
export type SpecialHoursRow = HoursValues["specialHours"][number];

export function toHoursValues(s: GymSettingsResponse): HoursValues {
  return {
    // Always 7 rows in the gym's order, even if the API ever sends them in another order.
    openingHours: WEEK_DAYS.map((day) => {
      const row = s.openingHours.find((h) => h.day === day);
      const open = !!row?.opensAt && !!row?.closesAt;
      return {
        day,
        closed: !open,
        opensAt: open ? hhmm(row?.opensAt ?? null) : "09:00",
        closesAt: open ? hhmm(row?.closesAt ?? null) : "22:00",
      };
    }),
    specialHours: s.specialHours.map((p) => {
      const open = !!p.opensAt && !!p.closesAt;
      return {
        startDate: p.startDate,
        endDate: p.endDate,
        labelEn: p.labelEn ?? "",
        labelAr: p.labelAr ?? "",
        closed: !open,
        opensAt: open ? hhmm(p.opensAt) : "",
        closesAt: open ? hhmm(p.closesAt) : "",
      };
    }),
  };
}

/** The API request: times get seconds, closed days and periods send null times. */
export function toHoursRequest(v: HoursValues): UpdateOpeningHoursRequest {
  return {
    openingHours: v.openingHours.map((row) => ({
      day: row.day as DayOfWeek,
      opensAt: row.closed ? null : withSeconds(row.opensAt),
      closesAt: row.closed ? null : withSeconds(row.closesAt),
    })),
    specialHours: v.specialHours.map((row) => ({
      startDate: row.startDate,
      endDate: row.endDate,
      labelEn: orNull(row.labelEn),
      labelAr: orNull(row.labelAr),
      opensAt: row.closed ? null : withSeconds(row.opensAt),
      closesAt: row.closed ? null : withSeconds(row.closesAt),
    })),
  };
}

/**
 * Where a 400 field error from the API goes on the hours form. The API names them like
 * "specialHours[2].endDate", "SpecialHours[2].ClosesAt" or "openingHours[3]".
 */
export function hoursFieldPath(apiKey: string): string | null {
  const path = apiKey
    .replace(/\[(\d+)\]/g, ".$1")
    .split(".")
    .map((part) => (part ? part[0].toLowerCase() + part.slice(1) : part))
    .join(".");
  if (/^openingHours\.\d+$/.test(path)) return `${path}.closesAt`;
  if (
    /^(openingHours|specialHours)\.\d+\.(startDate|endDate|labelEn|labelAr|opensAt|closesAt)$/.test(
      path,
    )
  )
    return path;
  return null;
}

// ---------- Business rules ----------

/** The business rules form. Values stay strings (inputs); they become numbers when sending. */
export function rulesSchema(t: ErrorText, tValidation: ValidationText) {
  const rules = validationRules(tValidation);
  const field = (name: keyof BusinessRulesDto) =>
    rules.wholeNumber(RULE_LIMITS[name].min, RULE_LIMITS[name].max);

  return z
    .object({
      maxSessionCapacity: field("maxSessionCapacity"),
      minSessionMinutes: field("minSessionMinutes"),
      maxSessionMinutes: field("maxSessionMinutes"),
      cancellationDeadlineHours: field("cancellationDeadlineHours"),
      minFreezeDays: field("minFreezeDays"),
      maxFreezeDays: field("maxFreezeDays"),
      maxTotalFreezeDays: field("maxTotalFreezeDays"),
      expiryReminderDays: field("expiryReminderDays"),
      maxStartDelayDays: field("maxStartDelayDays"),
    })
    .superRefine((v, ctx) => {
      if (Number(v.maxSessionMinutes) < Number(v.minSessionMinutes)) {
        ctx.addIssue({
          code: "custom",
          path: ["maxSessionMinutes"],
          message: t("maxSessionBelowMin"),
        });
      }
      if (Number(v.maxFreezeDays) < Number(v.minFreezeDays)) {
        ctx.addIssue({ code: "custom", path: ["maxFreezeDays"], message: t("maxFreezeBelowMin") });
      }
      if (Number(v.maxTotalFreezeDays) < Number(v.maxFreezeDays)) {
        ctx.addIssue({
          code: "custom",
          path: ["maxTotalFreezeDays"],
          message: t("totalFreezeBelowMax"),
        });
      }
    });
}

export type RulesValues = z.infer<ReturnType<typeof rulesSchema>>;

export function toRulesValues(r: BusinessRulesDto): RulesValues {
  return {
    maxSessionCapacity: String(r.maxSessionCapacity),
    minSessionMinutes: String(r.minSessionMinutes),
    maxSessionMinutes: String(r.maxSessionMinutes),
    cancellationDeadlineHours: String(r.cancellationDeadlineHours),
    minFreezeDays: String(r.minFreezeDays),
    maxFreezeDays: String(r.maxFreezeDays),
    maxTotalFreezeDays: String(r.maxTotalFreezeDays),
    expiryReminderDays: String(r.expiryReminderDays),
    maxStartDelayDays: String(r.maxStartDelayDays),
  };
}

export function toRulesRequest(v: RulesValues): BusinessRulesDto {
  return {
    maxSessionCapacity: Number(v.maxSessionCapacity),
    minSessionMinutes: Number(v.minSessionMinutes),
    maxSessionMinutes: Number(v.maxSessionMinutes),
    cancellationDeadlineHours: Number(v.cancellationDeadlineHours),
    minFreezeDays: Number(v.minFreezeDays),
    maxFreezeDays: Number(v.maxFreezeDays),
    maxTotalFreezeDays: Number(v.maxTotalFreezeDays),
    expiryReminderDays: Number(v.expiryReminderDays),
    maxStartDelayDays: Number(v.maxStartDelayDays),
  };
}

// ---------- Logo and hero image ----------

/** The two uploaded website images (PUT/DELETE /api/settings/logo and /api/settings/hero-image). */
export type BrandingImageKind = "logo" | "hero";

/** Same file rules as the API (which checks the file's bytes again): JPG, PNG or WEBP, at most 2 MB. */
export const BRANDING_IMAGE_TYPES = ["image/jpeg", "image/png", "image/webp"];
export const BRANDING_IMAGE_MAX_BYTES = 2 * 1024 * 1024;

/** What's wrong with a picked file before uploading (keys under GymSettings.images), or null. */
export function brandingImageProblem(file: File): "fileType" | "fileSize" | null {
  if (!BRANDING_IMAGE_TYPES.includes(file.type)) return "fileType";
  if (file.size > BRANDING_IMAGE_MAX_BYTES) return "fileSize";
  return null;
}
