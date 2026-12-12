import { useQuery } from "@tanstack/react-query";
import {
  getMemberCard,
  getMyCard,
  getMyPaymentReceipt,
  getPaymentReceipt,
} from "@/features/documents/api";
import { memberPortalKeys } from "@/features/member-portal/queries";
import { memberKeys } from "@/features/members/queries";
import { paymentKeys } from "@/features/payments/queries";

/**
 * The keys live under the data they are built from, so the usual invalidations refresh them too:
 * a member's card under the member (photo, memberships), the member's own documents under the
 * member portal (e.g. a new QR code), receipts under the payments.
 */
export const documentKeys = {
  memberCard: (memberId: number) => [...memberKeys.detail(memberId), "card"] as const,
  myCard: () => [...memberPortalKeys.all, "card"] as const,
  receipt: (paymentId: number) => [...paymentKeys.all, "receipt", paymentId] as const,
  myReceipt: (paymentId: number) => [...memberPortalKeys.all, "receipt", paymentId] as const,
};

/** enabled = false skips the request (e.g. the id in the URL isn't a number). */
export function useMemberCard(memberId: number, enabled = true) {
  return useQuery({
    queryKey: documentKeys.memberCard(memberId),
    queryFn: () => getMemberCard(memberId),
    enabled,
    // Always fresh when the card page opens: the photo, plan or QR code may have just changed.
    refetchOnMount: "always",
  });
}

export function useMyCard() {
  return useQuery({
    queryKey: documentKeys.myCard(),
    queryFn: getMyCard,
    // Always fresh when the card page opens (e.g. right after a new QR code).
    refetchOnMount: "always",
  });
}

export function usePaymentReceipt(paymentId: number, enabled = true) {
  return useQuery({
    queryKey: documentKeys.receipt(paymentId),
    queryFn: () => getPaymentReceipt(paymentId),
    enabled,
  });
}

export function useMyPaymentReceipt(paymentId: number, enabled = true) {
  return useQuery({
    queryKey: documentKeys.myReceipt(paymentId),
    queryFn: () => getMyPaymentReceipt(paymentId),
    enabled,
  });
}
