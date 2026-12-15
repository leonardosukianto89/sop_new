using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Integration;
using SOPAPPLICATION.Security;
using SOPDB.Persistence;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Integration;

namespace SOPDB.Security;

public sealed class FieldAccessService(
    ApplicationDbContext db) : IFieldAccessService
{
    public async Task<FieldAccessPolicy> GetPolicyAsync(
        ClaimsPrincipal principal,
        string resource,
        bool auditUnmasked = false,
        string? contextEntityId = null,
        CancellationToken cancellationToken = default)
    {
        if (principal.HasClaim(x => x.Type == IntegrationClaimTypes.ApiClientId))
        {
            return await GetApiClientPolicyAsync(
                principal,
                resource,
                auditUnmasked,
                contextEntityId,
                cancellationToken);
        }

        if (!Guid.TryParse(
                principal.FindFirstValue(ClaimTypes.NameIdentifier),
                out var userId))
        {
            return await GetApiClientPolicyAsync(
                principal,
                resource,
                auditUnmasked,
                contextEntityId,
                cancellationToken);
        }

        var user = await db.Users.AsNoTracking()
            .Where(x => x.Id == userId && !x.IsDeleted)
            .Select(x => new
            {
                x.IsBuiltinAdmin,
                x.PrimaryRoleId,
                x.Status
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null || user.Status != UserStatuses.Active)
        {
            return await GetApiClientPolicyAsync(
                principal,
                resource,
                auditUnmasked,
                contextEntityId,
                cancellationToken);
        }

        List<FieldAccessRule> rules;
        if (user.IsBuiltinAdmin)
        {
            rules = await db.FieldDefinitions.AsNoTracking()
                .Where(x => x.Resource == resource)
                .Select(x => new FieldAccessRule(
                    x.FieldKey,
                    x.SupportsTable,
                    x.DefaultTableOrder,
                    x.SupportsForm,
                    x.DefaultFormOrder,
                    false,
                    x.IsSensitive,
                    true))
                .ToListAsync(cancellationToken);
        }
        else if (user.PrimaryRoleId.HasValue)
        {
            rules = await (
                from field in db.FieldDefinitions.AsNoTracking()
                join access in db.RoleFieldAccesses.AsNoTracking()
                    on new
                    {
                        RoleId = user.PrimaryRoleId.Value,
                        FieldDefinitionId = field.Id
                    }
                    equals new
                    {
                        access.RoleId,
                        access.FieldDefinitionId
                    }
                where field.Resource == resource
                select new FieldAccessRule(
                    field.FieldKey,
                    access.TableVisible,
                    access.TableOrder,
                    access.FormVisible,
                    access.FormOrder,
                    access.IsReadOnly,
                    field.IsSensitive,
                    access.CanViewUnmasked))
                .ToListAsync(cancellationToken);
        }
        else
        {
            return Empty();
        }

        if (auditUnmasked &&
            rules.Any(x => x.IsSensitive && x.CanViewUnmasked))
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorUserId = userId,
                ActorName =
                    principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
                Action = "VIEW_UNMASKED",
                Resource = resource,
                EntityId = contextEntityId,
                IsSensitive = true,
                Summary =
                    "User mengakses field sensitive dengan permission View Unmasked."
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return new FieldAccessPolicy(
            rules.ToDictionary(x => x.FieldKey, StringComparer.Ordinal));
    }

    private async Task<FieldAccessPolicy> GetApiClientPolicyAsync(
        ClaimsPrincipal principal,
        string resource,
        bool auditUnmasked,
        string? contextEntityId,
        CancellationToken cancellationToken)
    {
        var apiClientIdValue =
            principal.FindFirstValue(IntegrationClaimTypes.ApiClientId);
        if (!Guid.TryParse(apiClientIdValue, out var apiClientId))
        {
            return Empty();
        }

        var now = DateTime.UtcNow;
        var client = await db.ApiClients.AsNoTracking()
            .Where(x => x.Id == apiClientId &&
                        x.Status == ApiClientStatuses.Active &&
                        x.ValidFrom <= now &&
                        (x.ValidUntil == null || x.ValidUntil > now))
            .Select(x => new
            {
                x.RoleId,
                x.Name,
                x.ClientId
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (client is null)
        {
            return Empty();
        }

        var rules = await (
            from field in db.FieldDefinitions.AsNoTracking()
            join access in db.RoleFieldAccesses.AsNoTracking()
                on new
                {
                    client.RoleId,
                    FieldDefinitionId = field.Id
                }
                equals new
                {
                    access.RoleId,
                    access.FieldDefinitionId
                }
            where field.Resource == resource
            select new FieldAccessRule(
                field.FieldKey,
                access.TableVisible,
                access.TableOrder,
                access.FormVisible,
                access.FormOrder,
                access.IsReadOnly,
                field.IsSensitive,
                access.CanViewUnmasked))
            .ToListAsync(cancellationToken);

        if (auditUnmasked &&
            rules.Any(x => x.IsSensitive && x.CanViewUnmasked))
        {
            db.AuditLogs.Add(new AuditLog
            {
                ActorName = $"API Client {client.ClientId}",
                Action = "VIEW_UNMASKED",
                Resource = resource,
                EntityId = contextEntityId,
                IsSensitive = true,
                Summary =
                    "API Client mengakses field sensitive dengan permission View Unmasked."
            });
            await db.SaveChangesAsync(cancellationToken);
        }

        return new FieldAccessPolicy(
            rules.ToDictionary(x => x.FieldKey, StringComparer.Ordinal));
    }

    public async Task<bool> CanEditAsync(
        ClaimsPrincipal principal,
        string resource,
        string fieldKey,
        CancellationToken cancellationToken = default)
    {
        var policy = await GetPolicyAsync(
            principal,
            resource,
            cancellationToken: cancellationToken);
        return policy.CanEdit(fieldKey);
    }

    private static FieldAccessPolicy Empty() =>
        new(new Dictionary<string, FieldAccessRule>());
}
