using GymManagementBLL.BusinessServices.Interfaces;
using GymManagementDAL.Entities;
using GymManagementDAL.Entities.Identity;
using GymManagementDAL.UnitOfWorkPattern;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GymManagementBLL.Common
{
    /// <summary>
    /// Who to email for a member and in which language: the member's name and email, and the preferred
    /// language of their login account ("en" when they have no account yet).
    /// </summary>
    public sealed class MemberRecipients(IUnitOfWork unitOfWork, UserManager<ApplicationUser> userManager)
    {
        public async Task<IReadOnlyDictionary<int, EmailRecipient>> GetAsync(IEnumerable<int> memberIds, CancellationToken ct = default)
        {
            var ids = memberIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<int, EmailRecipient>();

            var members = await unitOfWork.GetRepository<Member>().Query().IgnoreQueryFilters()
                .Where(m => ids.Contains(m.Id))
                .Select(m => new { m.Id, m.Name, m.Email, m.UserId })
                .ToListAsync(ct);

            var userIds = members.Where(m => m.UserId != null).Select(m => m.UserId!.Value).ToList();
            var languages = userIds.Count == 0
                ? new Dictionary<int, string>()
                : await userManager.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.PreferredLanguage, ct);

            // A member without an email (added by reception or imported) gets no emails.
            return members.Where(m => !string.IsNullOrWhiteSpace(m.Email)).ToDictionary(
                m => m.Id,
                m => new EmailRecipient(m.Name, m.Email!,
                    m.UserId is int uid && languages.TryGetValue(uid, out var lang) ? lang : "en"));
        }

        public async Task<EmailRecipient?> GetAsync(int memberId, CancellationToken ct = default)
            => (await GetAsync([memberId], ct)).GetValueOrDefault(memberId);
    }
}
