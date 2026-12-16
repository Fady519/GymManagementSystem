"use client";

import { useTranslations, type Messages } from "next-intl";

type ActionKey = keyof Messages["AuditLog"]["actions"];
type EntityKey = keyof Messages["AuditLog"]["entities"];

/**
 * Localized labels for the audit log's action names ("Membership.Refunded") and record types
 * ("Membership"). Unknown values (an API newer than the website) fall back to the raw text.
 */
export function useAuditLabels() {
  const tActions = useTranslations("AuditLog.actions");
  const tEntities = useTranslations("AuditLog.entities");
  return {
    action: (action: string) => {
      const key = action.replace(".", "_") as ActionKey;
      return tActions.has(key) ? tActions(key) : action;
    },
    entity: (entityType: string) => {
      const key = entityType as EntityKey;
      return tEntities.has(key) ? tEntities(key) : entityType;
    },
  };
}

/** Badge colour per action group: money/access red, settings blue, the rest neutral. */
export function actionTone(action: string): string {
  if (/Refunded|Cancelled|Deleted|Disabled|Rejected|TemporaryPassword|Deactivated/.test(action))
    return "border-destructive/30 bg-destructive/10 text-destructive";
  if (/PriceChanged|Frozen|Unfrozen/.test(action))
    return "border-warning/30 bg-warning/10 text-warning";
  if (/Approved|Enabled|Created|Activated/.test(action))
    return "border-success/30 bg-success/10 text-success";
  return "border-primary/30 bg-primary/10 text-primary";
}
