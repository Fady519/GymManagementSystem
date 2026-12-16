import { MembershipStateBadge } from "@/components/shared/membership-state-badge";
import type { MemberMembershipState } from "@/types";

/** Every overall member state, in display order (used by the member list filter). */
export const MEMBER_STATES: MemberMembershipState[] = [
  "Active",
  "Frozen",
  "Upcoming",
  "Expired",
  "None",
];

/**
 * A member's overall status (calculated by the API from their memberships).
 * A thin wrapper of the shared MembershipStateBadge, kept so existing imports keep working.
 */
export function MemberStateBadge({
  state,
  className,
}: {
  state: MemberMembershipState;
  className?: string;
}) {
  return <MembershipStateBadge kind="member" state={state} className={className} />;
}
