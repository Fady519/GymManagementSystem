import { useTranslations } from "next-intl";
import { Badge } from "@/components/ui/badge";
import { cn } from "@/lib/utils";
import type { MemberMembershipState, MembershipState } from "@/types";

type BadgeState = MembershipState | MemberMembershipState;

/** Badge colours per state, theme tokens only (they follow the brand colour and dark mode). */
const STATE_CLASSES: Record<BadgeState, string> = {
  Active: "border-success/30 bg-success/15 text-success",
  Frozen: "border-info/30 bg-info/15 text-info",
  Upcoming: "border-primary/30 bg-primary/10 text-primary",
  Expired: "border-warning/30 bg-warning/10 text-warning",
  Cancelled: "border-destructive/30 bg-destructive/10 text-destructive",
  None: "border-border bg-muted text-muted-foreground",
};

type MembershipStateBadgeProps =
  | {
      /** One membership (MembershipResponse.state). The default. */
      kind?: "membership";
      state: MembershipState;
      className?: string;
    }
  | {
      /** A member's overall status, calculated by the API from their memberships (MemberResponse.membershipState). */
      kind: "member";
      state: MemberMembershipState;
      className?: string;
    };

/**
 * The coloured badge for a membership state, the same everywhere it appears (member portal, member
 * list, membership pages). The label comes from the site language's messages.
 */
export function MembershipStateBadge({
  kind = "membership",
  state,
  className,
}: MembershipStateBadgeProps) {
  const tMembership = useTranslations("MemberPortal.states.membership");
  const tMember = useTranslations("Enums.MemberMembershipState");
  const label =
    kind === "member"
      ? tMember(state as MemberMembershipState)
      : tMembership(state as MembershipState);

  return (
    <Badge variant="outline" className={cn(STATE_CLASSES[state], className)}>
      {label}
    </Badge>
  );
}
