using GymManagementBLL.Abstractions;
using GymManagementBLL.Common;
using GymManagementBLL.DTOs.PaymentRequests;

namespace GymManagementBLL.BusinessServices.Interfaces
{
    /// <summary>
    /// Self-service payments: a member pays by InstaPay / mobile wallet / bank transfer and sends the reference
    /// and a screenshot (or pays online through the gateway); staff approve or reject.
    /// </summary>
    public interface IPaymentRequestService
    {
        #region Member

        Task<Result<PaymentOptionsResponse>> GetOptionsAsync(int memberId, CancellationToken ct = default);

        Task<IReadOnlyList<PaymentRequestResponse>> GetMineAsync(int memberId, CancellationToken ct = default);

        Task<Result<PaymentRequestResponse>> GetMineByIdAsync(int memberId, int id, CancellationToken ct = default);

        /// <param name="proof">The screenshot (optional), or null.</param>
        Task<Result<PaymentRequestResponse>> CreateAsync(int memberId, CreatePaymentRequestRequest request,
            Stream? proof, long proofLength, CancellationToken ct = default);

        Task<Result<OnlineCheckoutResponse>> StartOnlineAsync(int memberId, StartOnlinePaymentRequest request,
            string language, CancellationToken ct = default);

        Task<Result> CancelMineAsync(int memberId, int id, CancellationToken ct = default);

        #endregion

        #region Staff

        Task<PagedResult<PaymentRequestResponse>> GetAllAsync(PaymentRequestQuery query, CancellationToken ct = default);

        Task<PaymentRequestCountsResponse> GetCountsAsync(CancellationToken ct = default);

        Task<Result<PaymentRequestResponse>> GetByIdAsync(int id, CancellationToken ct = default);

        Task<Result<PaymentRequestResponse>> ApproveAsync(int id, ApprovePaymentRequestRequest request, int staffUserId,
            CancellationToken ct = default);

        Task<Result<PaymentRequestResponse>> RejectAsync(int id, RejectPaymentRequestRequest request, int staffUserId,
            CancellationToken ct = default);

        #endregion

        /// <summary>The screenshot. Staff may open any; a member only their own (memberId set).</summary>
        Task<Result<(Stream Content, string ContentType)>> GetProofAsync(int id, int? memberId, CancellationToken ct = default);

        #region Gateway

        /// <summary>
        /// A verified gateway result (signature already checked). Idempotent: the same event twice changes nothing.
        /// The amount and currency are compared with the request; a mismatch is never approved.
        /// </summary>
        Task<Result> HandleGatewayEventAsync(GatewayPaymentEvent paymentEvent, CancellationToken ct = default);

        /// <summary>Checks that this reference belongs to the member and is waiting for an online payment (Fake sandbox page).</summary>
        Task<Result<PaymentRequestResponse>> GetMineByReferenceAsync(int memberId, string reference, CancellationToken ct = default);

        #endregion
    }
}
