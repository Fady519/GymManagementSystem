using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;

namespace GymManagementBLL.Auditing
{
    /// <summary>
    /// Builds the "old → new" list of an audit row: take a <see cref="Snapshot"/> of the record (entity or DTO)
    /// before the change and another after it, then <see cref="Compare"/> them. Only simple values (text, numbers,
    /// dates, enums, booleans) are compared; navigation properties and collections are skipped (add them to the
    /// snapshot yourself as text when they matter, e.g. a plan's features).
    /// Fields that look like secrets (passwords, tokens, keys, invite links...) are always masked.
    /// </summary>
    public static class AuditDiff
    {
        public const string Masked = "***";

        /// <summary>Longer values are cut (an audit row is not a backup).</summary>
        public const int MaxValueLength = 1000;

        /// <summary>Never stored in clear, whatever the record (matched on the field name, case-insensitive).</summary>
        private static readonly string[] SecretMarkers =
        [
            "password", "token", "secret", "apikey", "hmac", "securitystamp", "concurrencystamp", "hash",
            "invitelink", "gatewayreference", "privatekey",
        ];

        /// <summary>Flags whose name contains a marker but that hold no secret (e.g. "must change password: true").</summary>
        private static readonly HashSet<string> NotSecret = new(StringComparer.OrdinalIgnoreCase) { "MustChangePassword" };

        /// <summary>Bookkeeping columns that change on every save and say nothing about the action.</summary>
        private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        {
            "Id", "CreatedAt", "UpdatedAt", "RowVersion", "IsDeleted", "DeletedAt",
        };

        private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertiesCache = new();

        public static bool IsSecret(string field)
        {
            if (NotSecret.Contains(field))
                return false;

            var name = field.Replace("_", "").Replace(".", "");
            return SecretMarkers.Any(m => name.Contains(m, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The simple values of an object as text, by property name (minus <paramref name="exclude"/>).</summary>
        public static Dictionary<string, string?> Snapshot(object? source, params string[] exclude)
        {
            var values = new Dictionary<string, string?>(StringComparer.Ordinal);
            if (source is null)
                return values;

            foreach (var property in PropertiesCache.GetOrAdd(source.GetType(), ReadableSimpleProperties))
            {
                if (Ignored.Contains(property.Name) || exclude.Contains(property.Name, StringComparer.Ordinal))
                    continue;

                values[property.Name] = Format(property.GetValue(source));
            }

            return values;
        }

        /// <summary>The fields whose value differs (fields missing on one side count as empty), secrets masked.</summary>
        public static List<AuditChange> Compare(IReadOnlyDictionary<string, string?> before, IReadOnlyDictionary<string, string?> after)
        {
            var changes = new List<AuditChange>();

            foreach (var field in before.Keys.Concat(after.Keys).Distinct(StringComparer.Ordinal))
            {
                before.TryGetValue(field, out var old);
                after.TryGetValue(field, out var @new);

                if (!string.Equals(old, @new, StringComparison.Ordinal))
                    changes.Add(Field(field, old, @new));
            }

            return changes;
        }

        public static List<AuditChange> Compare(object? before, object? after, params string[] exclude)
            => Compare(Snapshot(before, exclude), Snapshot(after, exclude));

        /// <summary>One change written by hand (value formatted and masked like the others).</summary>
        public static AuditChange Field(string field, object? old, object? @new)
            => IsSecret(field)
                ? new AuditChange(field, old is null ? null : Masked, @new is null ? null : Masked)
                : new AuditChange(field, Cut(old as string ?? Format(old)), Cut(@new as string ?? Format(@new)));

        /// <summary>Invariant text: 550.00, 2026-12-16T10:00:00Z, true, Monthly...</summary>
        public static string? Format(object? value) => value switch
        {
            null => null,
            string s => string.IsNullOrEmpty(s) ? null : s,
            bool b => b ? "true" : "false",
            decimal d => d.ToString("0.00", CultureInfo.InvariantCulture),
            DateTime dt => DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TimeOnly t => t.ToString("HH:mm", CultureInfo.InvariantCulture),
            DateTimeOffset dto => dto.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };

        private static string? Cut(string? value)
            => value is { Length: > MaxValueLength } ? value[..MaxValueLength] + "…" : value;

        private static PropertyInfo[] ReadableSimpleProperties(Type type)
            => type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && IsSimple(p.PropertyType))
                .ToArray();

        private static bool IsSimple(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;
            return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
                || type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(TimeOnly)
                || type == typeof(DateTimeOffset) || type == typeof(TimeSpan) || type == typeof(Guid);
        }
    }
}
