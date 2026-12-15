using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.MasterData;
using SOPDB.Configuration;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities.Integration;
using SOPMODEL.Entities.MasterData;

namespace SOPDB.MasterData;

public sealed partial class OperationalMasterService
{
    private CustomFieldRuntimeService PartnerCustomFields =>
        new(db, new FieldAccessService(db), permissionChecker);

    public async Task<OperationalMasterResult> CreateBusinessPartnerAsync(
        CreateBusinessPartnerCommand command, ClaimsPrincipal principal, CancellationToken cancellationToken = default)
    {
        if (!await permissionChecker.HasPermissionAsync(principal, PermissionResources.BusinessPartner, PermissionActions.Create))
            return Invalid("Akses membuat Business Partner tidak diberikan.");
        if (command.RequestId == Guid.Empty) return Invalid("Request identity wajib diisi.");
        var owner = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(owner)) return Invalid("Identitas pembuat tidak valid.");
        using var scope = new RecordCommandScope(db, PermissionResources.BusinessPartner, PermissionActions.Create);
        var key = "business-partner:create:" + command.RequestId.ToString("N");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(command))));
        var replay = await db.IdempotencyKeys.AsNoTracking().SingleOrDefaultAsync(x =>
            x.OwnerType == IntegrationOwnerTypes.User && x.OwnerId == owner && x.Key == key, cancellationToken);
        if (replay is not null)
            return replay.RequestHash == hash
                ? JsonSerializer.Deserialize<OperationalMasterResult>(replay.ResponseBodyJson!) ?? Invalid("Hasil request tidak tersedia.")
                : Invalid("Request identity sudah dipakai untuk data berbeda.");
        var errors = ValidatePartner(command.Name, command.PartnerType, command.TaxId, command.Phone, command.Email, command.Address);
        if (errors.Length > 0) return Invalid(errors);
        var partner = new BusinessPartner
        {
            Id = command.RequestId, Name = command.Name.Trim(), PartnerType = command.PartnerType, TaxId = Clean(command.TaxId),
            Phone = Clean(command.Phone), Email = Clean(command.Email), Address = Clean(command.Address), IsActive = command.IsActive
        };
        if (!await CanChangePartnerFieldsAsync(principal, new BusinessPartner(),
                new(partner.Id, 1, partner.Name, partner.PartnerType, partner.TaxId, partner.Phone, partner.Email, partner.Address, partner.IsActive), cancellationToken))
            return Invalid("Satu atau lebih field Business Partner tidak dapat diedit.");
        var custom = await PartnerCustomFields.PrepareMutationAsync(principal, PermissionResources.BusinessPartner,
            partner.Id, command.CustomDataPatch, "{}", partner.IsActive, PermissionActions.Create, cancellationToken);
        if (!custom.Succeeded) return Invalid(custom.Errors.ToArray());
        partner.CustomData = custom.NormalizedJson;
        partner.Code = await new MasterCodeService(db).NextCodeAsync("BUSINESS_PARTNER", "BP", 4);
        db.BusinessPartners.Add(partner);
        var result = OperationalMasterResult.Success(partner.Id, partner.Code, partner.Version);
        var now = DateTime.UtcNow;
        db.IdempotencyKeys.Add(new IdempotencyKey
        {
            OwnerType = IntegrationOwnerTypes.User, OwnerId = owner, Key = key, Method = "POST",
            RequestPath = "/MasterData/CreateBusinessPartner", RequestHash = hash, Resource = PermissionResources.BusinessPartner,
            EntityId = partner.Id.ToString(), Status = IdempotencyKeyStatuses.Completed, ResponseStatusCode = 200,
            ResponseBodyJson = JsonSerializer.Serialize(result), CreatedAt = now, LastSeenAt = now, CompletedAt = now, ExpiresAt = now.AddDays(30)
        });
        await WritePartnerAuditAsync(principal, "CREATE", partner, null, cancellationToken);
        return result;
    }

    private Task WritePartnerAuditAsync(ClaimsPrincipal principal, string action, BusinessPartner partner,
        string? previousCustomData, CancellationToken cancellationToken) =>
        audit.WriteAsync(principal, action, PermissionResources.BusinessPartner, partner.Id.ToString(),
            $"{(action == "CREATE" ? "membuat" : "mengubah")} Business Partner {partner.Code}.",
            before: previousCustomData is null ? null : new { Version = partner.Version - 1, CustomFields = JsonNode.Parse(previousCustomData) },
            after: new { partner.Id, partner.Code, partner.Version, CustomFields = JsonNode.Parse(partner.CustomData) },
            cancellationToken: cancellationToken, retainFullPayload: true);

    private async Task<bool> CanChangePartnerFieldsAsync(ClaimsPrincipal principal, BusinessPartner item,
        UpdateBusinessPartnerCommand command, CancellationToken token)
    {
        var policy = await new FieldAccessService(db).GetPolicyAsync(principal, PermissionResources.BusinessPartner, cancellationToken: token);
        var changed = new Dictionary<string, bool>
        {
            ["name"] = item.Name != command.Name.Trim(), ["partnerType"] = item.PartnerType != command.PartnerType,
            ["taxId"] = item.TaxId != Clean(command.TaxId), ["phone"] = item.Phone != Clean(command.Phone),
            ["email"] = item.Email != Clean(command.Email), ["address"] = item.Address != Clean(command.Address),
            ["isActive"] = item.IsActive != command.IsActive
        };
        return changed.All(x => !x.Value || policy.CanEdit(x.Key));
    }

    private static string[] ValidatePartner(string? name, string? type, string? taxId, string? phone, string? email, string? address)
    {
        var errors = ValidateRequired(name, "Nama business partner", 200)
            .Concat(ValidateAllowed(type, "Tipe partner", ["Customer", "Supplier", "Both"]))
            .ToList();
        if (taxId?.Length > 30 || phone?.Length > 50 || email?.Length > 254 || address?.Length > 500)
            errors.Add("Identitas/kontak Business Partner melebihi panjang maksimum.");
        if (!string.IsNullOrWhiteSpace(email) && !new EmailAddressAttribute().IsValid(email.Trim()))
            errors.Add("Format email tidak valid.");
        return errors.ToArray();
    }
}
