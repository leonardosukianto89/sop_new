using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Crm;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Crm;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.Crm;

public sealed class LeadService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    TransactionNumberService numberService,
    AuditService audit) : ILeadService
{
    public const string LeadDocumentType = "LEAD";

    public async Task<LeadResult> UpdateAsync(UpdateLeadCommand command, ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit))
            return LeadResult.Failure("Tidak memiliki akses mengubah Lead.");
        var actor = ActorId(principal);
        if (!actor.HasValue) return LeadResult.Failure("Identitas actor tidak valid.");
        var lead = await db.Leads.SingleOrDefaultAsync(x => x.Id == command.LeadId && !x.IsDeleted, cancellationToken);
        if (lead is null) return LeadResult.Failure("Lead tidak ditemukan.");
        if (lead.Version != command.BaseVersion)
            return LeadResult.Failure($"VERSION_CONFLICT: Lead sudah berubah. Version saat ini {lead.Version}.");
        if (lead.Status is LeadStatuses.Converted or LeadStatuses.Disqualified)
            return LeadResult.Failure("Lead Converted atau Disqualified tidak dapat diedit.");
        string name, source;
        try { name = Required(command.Name, "Name", 200); source = Required(command.Source, "Source", 100); }
        catch (InvalidOperationException exception) { return LeadResult.Failure(exception.Message); }
        var email = Clean(command.Email, 254)?.ToLowerInvariant();
        var phone = Clean(command.Phone, 50);
        if (email is null && phone is null) return LeadResult.Failure("Lead wajib memiliki email atau phone.");
        if (command.Score is < 0 or > 100 || command.EstimatedValue < 0)
            return LeadResult.Failure("Score wajib 0 sampai 100 dan estimated value tidak boleh negatif.");
        if (!await db.Users.AnyAsync(x => x.Id == command.OwnerUserId && !x.IsDeleted && x.Status == UserStatuses.Active, cancellationToken))
            return LeadResult.Failure("Owner Lead tidak valid atau tidak aktif.");
        if (!await db.Currencies.AnyAsync(x => x.Id == command.CurrencyId && x.IsActive && !x.IsDeleted, cancellationToken))
            return LeadResult.Failure("Currency Lead tidak valid atau tidak aktif.");
        if (await db.Leads.AnyAsync(x => x.Id != lead.Id && !x.IsDeleted && x.Status != LeadStatuses.Disqualified &&
                ((email != null && x.Email == email) || (phone != null && x.Phone == phone)), cancellationToken))
            return LeadResult.Failure("Lead aktif dengan email atau phone yang sama sudah ada.");
        var before = Snapshot(lead);
        lead.Name = name; lead.CompanyName = Clean(command.CompanyName, 200);
        lead.Email = email; lead.Phone = phone; lead.OwnerUserId = command.OwnerUserId;
        lead.CurrencyId = command.CurrencyId; lead.Source = source; lead.Score = command.Score;
        lead.EstimatedValue = command.EstimatedValue;
        lead.ExpectedCloseDate = BusinessDateClock.CalendarDateUtc(command.ExpectedCloseDate);
        lead.UpdatedAt = DateTime.UtcNow; lead.UpdatedBy = actor.Value; lead.Version++;
        await db.SaveChangesAsync(cancellationToken);
        await audit.WriteAsync(principal, "UPDATE", PermissionResources.Lead, lead.Id.ToString(),
            $"mengubah Lead {lead.Number}.", before, Snapshot(lead), cancellationToken: cancellationToken);
        return LeadResult.Success(lead.Id, lead.Number, lead.Version);
    }

    public async Task<LeadResult> CreateAsync(
        CreateLeadCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Create))
        {
            return LeadResult.Failure("Tidak memiliki akses membuat Lead.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return LeadResult.Failure("Identitas actor tidak valid.");
        }

        string name;
        string source;
        string customData;
        try
        {
            name = Required(command.Name, "Name", 200);
            source = Required(command.Source, "Source", 100);
            customData = NormalizeJsonObject(command.CustomData);
        }
        catch (InvalidOperationException exception)
        {
            return LeadResult.Failure(exception.Message);
        }
        var email = Clean(command.Email, 254)?.ToLowerInvariant();
        var phone = Clean(command.Phone, 50);
        if (email is null && phone is null)
        {
            return LeadResult.Failure("Lead wajib memiliki email atau phone.");
        }
        if (command.Score is < 0 or > 100 || command.EstimatedValue < 0m)
        {
            return LeadResult.Failure(
                "Score wajib 0 sampai 100 dan estimated value tidak boleh negatif.");
        }
        if (!await db.Users.AsNoTracking().AnyAsync(
                x => x.Id == command.OwnerUserId &&
                     x.Status == UserStatuses.Active &&
                     !x.IsDeleted,
                cancellationToken))
        {
            return LeadResult.Failure("Owner Lead tidak valid atau tidak aktif.");
        }
        if (!await db.Currencies.AsNoTracking().AnyAsync(
                x => x.Id == command.CurrencyId && x.IsActive && !x.IsDeleted,
                cancellationToken))
        {
            return LeadResult.Failure("Currency Lead tidak valid atau tidak aktif.");
        }
        if (await db.Leads.AsNoTracking().AnyAsync(
                x => !x.IsDeleted && x.Status != LeadStatuses.Disqualified &&
                     ((email != null && x.Email == email) ||
                      (phone != null && x.Phone == phone)),
                cancellationToken))
        {
            return LeadResult.Failure(
                "Lead aktif dengan email atau phone yang sama sudah ada.");
        }

        var now = DateTime.UtcNow;
        var lead = new Lead
        {
            Number = await numberService.NextAsync(
                LeadDocumentType, "LD", 5),
            Name = name,
            CompanyName = Clean(command.CompanyName, 200),
            Email = email,
            Phone = phone,
            OwnerUserId = command.OwnerUserId,
            CurrencyId = command.CurrencyId,
            Status = LeadStatuses.New,
            Source = source,
            Score = command.Score,
            EstimatedValue = command.EstimatedValue,
            ExpectedCloseDate = BusinessDateClock.CalendarDateUtc(command.ExpectedCloseDate),
            CustomData = customData,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.Leads.Add(lead);
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CREATE",
            PermissionResources.Lead,
            lead.Id.ToString(),
            $"membuat Lead {lead.Number}.",
            after: Snapshot(lead),
            cancellationToken: cancellationToken);
        return LeadResult.Success(lead.Id, lead.Number, lead.Version);
    }

    public async Task<LeadResult> ConvertToOpportunityAsync(
        ConvertLeadToOpportunityCommand command,
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!await CanAsync(principal, PermissionActions.Edit) ||
            !await permissionChecker.HasPermissionAsync(
                principal,
                PermissionResources.Opportunity,
                PermissionActions.Create))
        {
            return LeadResult.Failure(
                "Tidak memiliki akses convert Lead ke Opportunity.");
        }
        var actorId = ActorId(principal);
        if (!actorId.HasValue)
        {
            return LeadResult.Failure("Identitas actor tidak valid.");
        }
        var lead = await db.Leads.SingleOrDefaultAsync(
            x => x.Id == command.LeadId && !x.IsDeleted,
            cancellationToken);
        if (lead is null)
        {
            return LeadResult.Failure("Lead tidak ditemukan.");
        }
        if (lead.Version != command.BaseVersion)
        {
            return LeadResult.Failure(
                $"VERSION_CONFLICT: Lead sudah berubah. Version saat ini {lead.Version}.");
        }
        if (lead.Status == LeadStatuses.Converted)
        {
            return LeadResult.Success(
                lead.Id,
                lead.Number,
                lead.Version,
                lead.ConvertedBusinessPartnerId,
                lead.ConvertedOpportunityId);
        }
        if (lead.Status == LeadStatuses.Disqualified)
        {
            return LeadResult.Failure("Lead Disqualified tidak dapat dikonversi.");
        }
        if (command.Probability is < 0 or > 100)
        {
            return LeadResult.Failure("Probability wajib 0 sampai 100.");
        }

        await using var transaction = db.Database.IsRelational() && db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        BusinessPartner? partner = null;
        if (command.BusinessPartnerId.HasValue)
        {
            partner = await db.BusinessPartners.SingleOrDefaultAsync(
                x => x.Id == command.BusinessPartnerId &&
                     x.IsActive &&
                     (x.PartnerType == "Customer" ||
                      x.PartnerType == "Both" ||
                      x.PartnerType == "Prospect"),
                cancellationToken);
            if (partner is null)
            {
                return LeadResult.Failure(
                    "Business Partner customer/prospect tidak valid.");
            }
        }
        else
        {
            partner = await db.BusinessPartners.FirstOrDefaultAsync(
                x => x.IsActive &&
                     ((lead.Email != null && x.Email == lead.Email) ||
                      (lead.Phone != null && x.Phone == lead.Phone)),
                cancellationToken);
            if (partner is null)
            {
                partner = new BusinessPartner
                {
                    Code = await codeService.NextCodeAsync(
                        PermissionResources.BusinessPartner, "BP", 4),
                    Name = lead.CompanyName ?? lead.Name,
                    PartnerType = "Customer",
                    Phone = lead.Phone,
                    Email = lead.Email,
                    IsActive = true,
                    UpdatedBy = actorId.Value
                };
                db.BusinessPartners.Add(partner);
            }
        }

        var title = Clean(command.OpportunityTitle, 200);
        if (title is null)
        {
            return LeadResult.Failure("Opportunity title wajib diisi.");
        }
        var now = DateTime.UtcNow;
        var opportunity = new Opportunity
        {
            LeadId = lead.Id,
            BusinessPartnerId = partner.Id,
            OwnerUserId = lead.OwnerUserId,
            CurrencyId = lead.CurrencyId,
            Number = await numberService.NextAsync(
                OpportunityService.OpportunityDocumentType, "OPP", 4),
            Title = title,
            Stage = OpportunityStages.Qualified,
            Status = OpportunityStatuses.Open,
            Probability = command.Probability,
            EstimatedValue = lead.EstimatedValue,
            Source = lead.Source,
            LeadScore = lead.Score,
            ExpectedCloseDate = lead.ExpectedCloseDate,
            CustomData = lead.CustomData,
            CreatedAt = now,
            CreatedBy = actorId.Value,
            UpdatedAt = now,
            UpdatedBy = actorId.Value
        };
        db.Opportunities.Add(opportunity);
        lead.Status = LeadStatuses.Converted;
        lead.ConvertedBusinessPartnerId = partner.Id;
        lead.ConvertedOpportunityId = opportunity.Id;
        lead.ConvertedAt = now;
        lead.ConvertedBy = actorId.Value;
        lead.UpdatedAt = now;
        lead.UpdatedBy = actorId.Value;
        lead.Version++;
        await db.SaveChangesAsync(cancellationToken);

        await audit.WriteAsync(
            principal,
            "CONVERT_TO_OPPORTUNITY",
            PermissionResources.Lead,
            lead.Id.ToString(),
            $"convert Lead {lead.Number} ke Opportunity {opportunity.Number}.",
            after: new
            {
                Lead = Snapshot(lead),
                BusinessPartnerId = partner.Id,
                OpportunityId = opportunity.Id
            },
            cancellationToken: cancellationToken);
        if (transaction is not null)
        {
            await transaction.CommitAsync(cancellationToken);
        }
        return LeadResult.Success(
            lead.Id,
            lead.Number,
            lead.Version,
            partner.Id,
            opportunity.Id);
    }

    private Task<bool> CanAsync(ClaimsPrincipal principal, string action) =>
        permissionChecker.HasPermissionAsync(
            principal, PermissionResources.Lead, action);

    private static Guid? ActorId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var id) ? id : null;
    }

    private static string Required(string? value, string name, int maxLength) =>
        Clean(value, maxLength) ??
        throw new InvalidOperationException($"{name} wajib diisi.");

    private static string? Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }

    private static string NormalizeJsonObject(string? json)
    {
        var candidate = string.IsNullOrWhiteSpace(json) ? "{}" : json.Trim();
        try
        {
            using var document = JsonDocument.Parse(candidate);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new InvalidOperationException(
                    "Custom data Lead harus berupa object JSON.");
            }
            return document.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(
                "Custom data Lead harus berupa JSON valid.");
        }
    }

    private static object Snapshot(Lead lead) => new
    {
        lead.Id,
        lead.Number,
        lead.Name,
        lead.CompanyName,
        lead.Email,
        lead.Phone,
        lead.OwnerUserId,
        lead.CurrencyId,
        lead.Status,
        lead.Source,
        lead.Score,
        lead.EstimatedValue,
        lead.ExpectedCloseDate,
        lead.ConvertedBusinessPartnerId,
        lead.ConvertedOpportunityId,
        lead.Version
    };
}
