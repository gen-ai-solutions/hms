using Hms.Application.Identity;
using Hms.Domain.Audit;
using Hms.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Hms.Infrastructure.Auditing;

/// <summary>
/// Writes an audit entry for every create, change and delete of an <see cref="IAuditable"/>
/// record, and for changes to the account fields people care about. The entries are
/// saved in the same transaction as the change, so there is never a change without its
/// audit line (or the other way round).
/// </summary>
/// <remarks>
/// Changes record only the fields that changed, with before and after values. Secrets are
/// never copied: encrypted columns and health details are shown as "(changed)", clinical
/// records (<see cref="IClinicalRecord"/>) show only which fields changed, and Identity's password
/// hash, security stamp and lockout counters are not audited at all (failed logins have
/// their own entries).
/// </remarks>
internal sealed class AuditSaveChangesInterceptor(AuditContext context) : SaveChangesInterceptor
{
    /// <summary>
    /// Columns whose values must never reach the log: secrets, and a patient's health details,
    /// because management reads the audit log and does not see clinical information.
    /// </summary>
    private static readonly HashSet<string> MaskedProperties = new(StringComparer.Ordinal)
    {
        "NationalIdEncrypted",
        "Allergies",
        "NoKnownAllergies",
        "BloodGroup",
    };

    private static readonly HashSet<string> AuditedUserProperties = new(StringComparer.Ordinal)
    {
        nameof(ApplicationUser.FullName),
        nameof(ApplicationUser.PhoneNumber),
        nameof(ApplicationUser.Email),
        nameof(ApplicationUser.Role),
        nameof(ApplicationUser.IsActive),
    };

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        AddEntries(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        AddEntries(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private void AddEntries(DbContext? db)
    {
        if (db is null) return;
        db.ChangeTracker.DetectChanges();
        var entries = new List<AuditEntry>();

        foreach (var entry in db.ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;
            switch (entry.Entity)
            {
                case IClinicalRecord clinical:
                    entries.AddRange(Describe(entry, clinical.Id, entry.Metadata.ClrType.Name, _ => true, maskAll: true));
                    break;
                case IAuditable auditable:
                    entries.AddRange(Describe(entry, auditable.Id, entry.Metadata.ClrType.Name, _ => true));
                    break;
                case ApplicationUser user:
                    entries.AddRange(Describe(entry, user.Id, "User", AuditedUserProperties.Contains));
                    break;
            }
        }

        if (entries.Count > 0)
        {
            db.Set<AuditEntry>().AddRange(entries);
        }
    }

    private IEnumerable<AuditEntry> Describe(EntityEntry entry, Guid id, string entityType, Func<string, bool> include, bool maskAll = false)
    {
        var action = entry.State switch
        {
            EntityState.Added => AuditAction.Create,
            EntityState.Deleted => AuditAction.Delete,
            _ => AuditAction.Update,
        };

        var changes = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var property in entry.Properties)
        {
            var name = property.Metadata.Name.TrimStart('_');
            name = char.ToUpperInvariant(name[0]) + name[1..];
            if (property.Metadata.IsPrimaryKey() || name is "HospitalId" or "UpdatedAt" or "CreatedAt") continue;
            if (!include(name)) continue;

            var before = action == AuditAction.Create ? null : property.OriginalValue;
            var after = action == AuditAction.Delete ? null : property.CurrentValue;
            if (action == AuditAction.Update && (!property.IsModified || Equals(before, after) || SameJson(before, after))) continue;
            if (action == AuditAction.Create && after is null) continue;

            changes[ToCamel(name)] = maskAll || MaskedProperties.Contains(name)
                ? new { changed = true }
                : action switch
                {
                    AuditAction.Create => new { after },
                    AuditAction.Delete => new { before },
                    _ => (object)new { before, after },
                };
        }

        if (action == AuditAction.Update && changes.Count == 0) yield break;

        // Role changes and account switches get their own, easier to search, actions.
        if (entityType == "User" && action == AuditAction.Update)
        {
            if (changes.ContainsKey("role")) action = AuditAction.RoleChanged;
            else if (changes.Count == 1 && changes.ContainsKey("isActive"))
            {
                action = entry.Property(nameof(ApplicationUser.IsActive)).CurrentValue is true
                    ? AuditAction.AccountEnabled
                    : AuditAction.AccountDisabled;
            }
        }

        yield return context.Create(action, entityType, id.ToString(), changes);
    }

    private static bool SameJson(object? a, object? b) =>
        a is not null && b is not null && a.GetType() == b.GetType() && a is System.Collections.IEnumerable
        && System.Text.Json.JsonSerializer.Serialize(a, AuditContext.JsonOptions) == System.Text.Json.JsonSerializer.Serialize(b, AuditContext.JsonOptions);

    private static string ToCamel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
