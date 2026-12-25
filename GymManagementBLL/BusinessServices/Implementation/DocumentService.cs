using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.Documents;
using GymManagementBLL.DTOs.Members;
using GymManagementBLL.Errors;
using GymManagementBLL.Options;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Enums;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace GymManagementBLL.BusinessServices.Implementation
{
    /// <summary>Data for the printable membership card and payment receipts.</summary>
    public interface IDocumentService
    {
        Task<Result<MembershipCardResponse>> GetCardAsync(int memberId, CancellationToken ct = default);

        /// <param name="paymentId">The payment.</param>
        /// <param name="onlyForMemberId">Member portal: the receipt must belong to this member (else 404, so ids can't be probed).</param>
        /// <param name="ct">Cancellation token.</param>
        Task<Result<ReceiptResponse>> GetReceiptAsync(int paymentId, int? onlyForMemberId = null, CancellationToken ct = default);
    }

    public class DocumentService(
        IUnitOfWork unitOfWork,
        IFileStorage fileStorage,
        IGymSettingsCache settings,
        IClock clock,
        IOptions<GymOptions> gymOptions) : IDocumentService
    {
        public async Task<Result<MembershipCardResponse>> GetCardAsync(int memberId, CancellationToken ct = default)
        {
            var member = await unitOfWork.GetRepository<Member>().Query()
                .Where(m => m.Id == memberId)
                .Select(m => new { m.Id, m.Name, m.Photo, m.CheckInToken })
                .FirstOrDefaultAsync(ct);

            if (member is null)
                return MemberErrors.NotFound(memberId);

            var now = clock.UtcNow;

            // The membership on the card: the one running now (frozen counts), else the next one that starts later.
            var memberships = await unitOfWork.GetRepository<Membership>().Query()
                .Where(m => m.MemberId == memberId && m.Status != MembershipStatus.Cancelled && m.EndDate > now)
                .OrderBy(m => m.StartDate)
                .Select(m => new { m.PlanName, m.PlanNameAr, m.StartDate, m.EndDate, m.Status, m.FrozenUntil })
                .ToListAsync(ct);

            var current = memberships.FirstOrDefault(m => m.StartDate <= now) ?? memberships.FirstOrDefault();
            var state = current is null
                ? (await unitOfWork.GetRepository<Membership>().AnyAsync(m => m.MemberId == memberId && m.Status != MembershipStatus.Cancelled, ct)
                    ? MemberMembershipState.Expired : MemberMembershipState.None)
                : current.Status == MembershipStatus.Frozen && current.FrozenUntil > now ? MemberMembershipState.Frozen
                : current.StartDate <= now ? MemberMembershipState.Active
                : MemberMembershipState.Upcoming;

            return new MembershipCardResponse(
                await HeaderAsync(ct),
                member.Id,
                DocumentNumbers.Member(member.Id),
                member.Name,
                member.Photo is null ? null : fileStorage.GetPublicUrl(MemberService.PhotoFolder, member.Photo),
                state,
                current?.PlanName,
                current?.PlanNameAr,
                current?.EndDate,
                member.CheckInToken,
                current?.StartDate);
        }

        public async Task<Result<ReceiptResponse>> GetReceiptAsync(int paymentId, int? onlyForMemberId = null, CancellationToken ct = default)
        {
            // History: a receipt still prints after the member was deleted.
            var payment = await unitOfWork.GetRepository<Payment>().Query().IgnoreQueryFilters()
                .Where(p => p.Id == paymentId)
                .Select(p => new
                {
                    p.Id,
                    p.PaidAt,
                    p.Type,
                    p.Method,
                    p.Amount,
                    p.Notes,
                    p.Reference,
                    ReceivedBy = p.ReceivedByUser != null ? p.ReceivedByUser.FullName : null,
                    p.MembershipId,
                    p.Membership.MemberId,
                    MemberName = p.Membership.Member.Name,
                    MemberPhone = p.Membership.Member.Phone,
                    p.Membership.PlanName,
                    p.Membership.PlanNameAr,
                    p.Membership.StartDate,
                    p.Membership.EndDate,
                    p.Membership.PricePaid,
                    Refunded = p.Membership.Payments.Where(r => r.Type == PaymentType.Refund).Sum(r => (decimal?)r.Amount) ?? 0,
                    // Paid for this membership up to and including this payment (to show what was still due after it).
                    PaidSoFar = p.Membership.Payments.Where(r => r.Type != PaymentType.Refund && r.Id <= p.Id).Sum(r => (decimal?)r.Amount) ?? 0,
                })
                .FirstOrDefaultAsync(ct);

            if (payment is null || (onlyForMemberId is not null && payment.MemberId != onlyForMemberId))
                return PaymentErrors.NotFound(paymentId);

            return new ReceiptResponse(
                await HeaderAsync(ct),
                DocumentNumbers.Receipt(payment.Id),
                payment.Id,
                payment.PaidAt,
                payment.Type,
                payment.Method,
                payment.Amount,
                payment.Type == PaymentType.Refund ? 0 : payment.Refunded,
                payment.Notes,
                payment.Reference,
                payment.ReceivedBy,
                payment.MemberId,
                DocumentNumbers.Member(payment.MemberId),
                payment.MemberName,
                payment.MemberPhone,
                payment.MembershipId,
                payment.PlanName,
                payment.PlanNameAr,
                payment.StartDate,
                payment.EndDate,
                payment.PricePaid,
                payment.Type == PaymentType.Refund ? 0 : Math.Max(0, payment.PricePaid - payment.PaidSoFar));
        }

        private async Task<GymHeaderDto> HeaderAsync(CancellationToken ct)
        {
            var gym = await settings.GetAsync(ct);
            return new GymHeaderDto(
                gym.GymName,
                gym.Address ?? "",
                gym.Phone ?? "",
                gym.Email ?? "",
                gym.LogoFile is null ? null : fileStorage.GetPublicUrl(GymSettingsService.BrandingFolder, gym.LogoFile),
                gymOptions.Value.TimeZoneId);
        }
    }
}
