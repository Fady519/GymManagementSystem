using GymManagementBLL.Abstractions;
using GymManagementDAL.Entities;
using GymManagementDAL.UnitOfWorkPattern;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace GymManagementBLL.Auditing
{
    /// <summary>
    /// Adds audit rows to the current unit of work. The actor (account id, name, email snapshot) and the client IP
    /// come from the current request; outside a request the actor is "System".
    /// </summary>
    public sealed class AuditTrail(IUnitOfWork unitOfWork, IAuditActorAccessor actorAccessor, IClock clock) : IAuditTrail
    {
        internal static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            // Arabic stays readable in the database (the values are only ever read back by the API).
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        public void Record(AuditEntry entry)
        {
            var actor = actorAccessor.Current ?? AuditActor.System;

            // Defence in depth: whatever a caller passed, a secret field is never stored in clear.
            var changes = entry.Changes?
                .Select(c => AuditDiff.IsSecret(c.Field) ? AuditDiff.Field(c.Field, c.Old, c.New) : c)
                .ToList();

            unitOfWork.GetRepository<AuditLog>().Add(new AuditLog
            {
                CreatedAt = clock.UtcNow,
                ActorUserId = actor.UserId,
                ActorName = Cut(actor.Name, 150) ?? "Unknown",
                ActorEmail = Cut(actor.Email, 256),
                ActorIp = Cut(actor.Ip, 64),
                Action = entry.Action,
                EntityType = entry.EntityType,
                EntityId = Cut(entry.EntityId, 64),
                Summary = Cut(entry.Summary, 500) ?? entry.Action,
                Changes = changes is { Count: > 0 } ? JsonSerializer.Serialize(changes, JsonOptions) : null,
            });
        }

        public async Task RecordAsync(AuditEntry entry, CancellationToken ct = default)
        {
            Record(entry);
            await unitOfWork.SaveChangesAsync(ct);
        }

        private static string? Cut(string? value, int max)
            => string.IsNullOrWhiteSpace(value) ? null : value.Length <= max ? value : value[..max];
    }
}
