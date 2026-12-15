using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SOPAPPLICATION.Configuration;
using SOPDB.Persistence;
using SOPDB.Security;
using SOPDB.Services;
using SOPMODEL.Entities;
using SOPMODEL.Entities.Configuration;

namespace SOPDB.Configuration;

public sealed class FormConfigurationService(
    ApplicationDbContext db,
    IPermissionChecker permissionChecker,
    MasterCodeService codeService,
    FormLayoutValidator validator) : IFormConfigurationService
{
    public async Task<FormCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateFormDefinitionCommand command,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Create))
        {
            return Fail("Permission Create Form Configuration diperlukan.");
        }
        var resource = NormalizeResource(command.Resource);
        var context = NormalizeContext(command.Context);
        if (string.IsNullOrWhiteSpace(command.Name) ||
            command.Name.Trim().Length > 200)
        {
            return Fail("Nama form wajib dan maksimum 200 karakter.");
        }
        if (await db.FormDefinitions.AnyAsync(
                x => x.Resource == resource &&
                     x.Context == context,
                cancellationToken))
        {
            return Fail(
                $"Form {resource}/{context} sudah tersedia. Gunakan version baru.");
        }
        var validation = await validator.ValidateAsync(
            resource, context, command.LayoutJson, cancellationToken);
        if (!validation.Succeeded)
        {
            return Fail(string.Join(" ", validation.Errors));
        }

        var definition = new FormDefinition
        {
            Code = await codeService.NextCodeAsync("FORM", "FRM", 4),
            Name = command.Name.Trim(),
            Resource = resource,
            Context = context,
            CreatedBy = actorId.Value,
            UpdatedBy = actorId.Value
        };
        var version = new FormVersion
        {
            FormDefinitionId = definition.Id,
            VersionNumber = 1,
            LayoutJson = validation.NormalizedLayoutJson,
            CreatedBy = actorId.Value
        };
        db.FormDefinitions.Add(definition);
        db.FormVersions.Add(version);
        db.AuditLogs.Add(Audit(
            principal,
            "FORM_CREATE",
            definition.Id,
            $"Form {definition.Code} {resource}/{context} v1 dibuat sebagai Draft."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<FormCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        string layoutJson,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Form Configuration diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Fail(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != FormVersionStatuses.Draft)
        {
            return Fail(
                "Hanya Form Draft yang dapat diedit. Clone version terlebih dahulu.");
        }
        var validation = await validator.ValidateAsync(
            definition.Resource,
            definition.Context,
            layoutJson,
            cancellationToken);
        if (!validation.Succeeded)
        {
            return Fail(string.Join(" ", validation.Errors));
        }
        version.LayoutJson = validation.NormalizedLayoutJson;
        version.TestedAt = null;
        version.TestedBy = null;
        version.TestResultJson = null;
        version.Version++;
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "FORM_DRAFT_UPDATE",
            definition.Id,
            $"Form {definition.Code} Draft v{version.VersionNumber} diperbarui."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<FormCommandResult> MoveToTestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Test))
        {
            return Fail("Permission Test Form Configuration diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Fail(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != FormVersionStatuses.Draft)
        {
            return Fail("Hanya Form Draft yang dapat dipindahkan ke Test.");
        }
        var validation = await validator.ValidateAsync(
            definition.Resource,
            definition.Context,
            version.LayoutJson,
            cancellationToken);
        if (!validation.Succeeded)
        {
            return Fail(string.Join(" ", validation.Errors));
        }
        version.Status = FormVersionStatuses.Test;
        version.TestedAt = DateTime.UtcNow;
        version.TestedBy = actorId.Value;
        version.TestResultJson =
            System.Text.Json.JsonSerializer.Serialize(new
            {
                succeeded = true,
                errors = Array.Empty<string>(),
                warnings = validation.Warnings
            });
        version.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "FORM_TEST",
            definition.Id,
            $"Form {definition.Code} v{version.VersionNumber} lolos Test."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<FormCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Publish))
        {
            return Fail("Permission Publish Form Configuration diperlukan.");
        }
        var loaded = await LoadAsync(
            versionId, expectedVersion, cancellationToken);
        if (loaded.Error is not null) return Fail(loaded.Error);
        var (definition, version) = loaded.Value;
        if (version.Status != FormVersionStatuses.Test)
        {
            return Fail("Hanya Form berstatus Test yang dapat dipublish.");
        }
        var validation = await validator.ValidateAsync(
            definition.Resource,
            definition.Context,
            version.LayoutJson,
            cancellationToken);
        if (!validation.Succeeded)
        {
            return Fail(string.Join(" ", validation.Errors));
        }

        var now = DateTime.UtcNow;
        var published = await db.FormVersions
            .Where(x =>
                x.FormDefinitionId == definition.Id &&
                x.Status == FormVersionStatuses.Published)
            .ToListAsync(cancellationToken);
        foreach (var previous in published)
        {
            previous.Status = FormVersionStatuses.Retired;
            previous.RetiredAt = now;
            previous.RetiredBy = actorId.Value;
            previous.Version++;
        }
        version.Status = FormVersionStatuses.Published;
        version.PublishedAt = now;
        version.PublishedBy = actorId.Value;
        version.Version++;
        definition.IsActive = true;
        definition.UpdatedAt = now;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "FORM_PUBLISH",
            definition.Id,
            $"Form {definition.Code} v{version.VersionNumber} dipublish; layout menjadi immutable."));
        return await SaveAsync(definition, version, cancellationToken);
    }

    public async Task<FormCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default)
    {
        var actorId = UserId(principal);
        if (!actorId.HasValue ||
            !await HasAsync(principal, PermissionActions.Edit))
        {
            return Fail("Permission Edit Form Configuration diperlukan.");
        }
        var source = await db.FormVersions.SingleOrDefaultAsync(
            x => x.Id == sourceVersionId,
            cancellationToken);
        if (source is null)
        {
            return Fail("Form version tidak ditemukan.");
        }
        var definition = await db.FormDefinitions.SingleAsync(
            x => x.Id == source.FormDefinitionId,
            cancellationToken);
        if (await db.FormVersions.AnyAsync(
                x => x.FormDefinitionId == definition.Id &&
                     x.Status == FormVersionStatuses.Draft,
                cancellationToken))
        {
            return Fail("Masih ada Draft aktif untuk form ini.");
        }
        var next = await db.FormVersions
            .Where(x => x.FormDefinitionId == definition.Id)
            .MaxAsync(x => x.VersionNumber, cancellationToken) + 1;
        var clone = new FormVersion
        {
            FormDefinitionId = definition.Id,
            VersionNumber = next,
            LayoutJson = source.LayoutJson,
            CreatedBy = actorId.Value
        };
        db.FormVersions.Add(clone);
        definition.UpdatedAt = DateTime.UtcNow;
        definition.UpdatedBy = actorId.Value;
        definition.Version++;
        db.AuditLogs.Add(Audit(
            principal,
            "FORM_CLONE",
            definition.Id,
            $"Form v{source.VersionNumber} di-clone menjadi Draft v{next}."));
        return await SaveAsync(definition, clone, cancellationToken);
    }

    public async Task<FormPreviewResult> PreviewAsync(
        ClaimsPrincipal principal,
        FormPreviewRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!await HasAsync(principal, PermissionActions.View))
        {
            return new(
                false, null, "{}", [],
                "Permission View Form Configuration diperlukan.");
        }
        var runtime = new FormRuntimeService(
            db,
            permissionChecker,
            new SOPDB.Security.FieldAccessService(db),
            validator);
        return await runtime.PreviewAsync(
            principal, request, cancellationToken);
    }

    private async Task<(
        (FormDefinition Definition, FormVersion Version) Value,
        string? Error)> LoadAsync(
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        var version = await db.FormVersions.SingleOrDefaultAsync(
            x => x.Id == versionId,
            cancellationToken);
        if (version is null)
        {
            return (default, "Form version tidak ditemukan.");
        }
        if (version.Version != expectedVersion)
        {
            return (
                default,
                "Form version telah berubah. Muat ulang sebelum menyimpan.");
        }
        var definition = await db.FormDefinitions.SingleAsync(
            x => x.Id == version.FormDefinitionId,
            cancellationToken);
        return ((definition, version), null);
    }

    private async Task<FormCommandResult> SaveAsync(
        FormDefinition definition,
        FormVersion version,
        CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return new(true, definition.Id, version.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Fail("Form berubah bersamaan. Muat ulang.");
        }
        catch (DbUpdateException)
        {
            return Fail("Form melanggar constraint konfigurasi.");
        }
    }

    private Task<bool> HasAsync(
        ClaimsPrincipal principal,
        string action) =>
        permissionChecker.HasPermissionAsync(
            principal,
            PermissionResources.FormConfiguration,
            action);

    private static string NormalizeResource(string resource) =>
        (resource ?? string.Empty).Trim().ToUpperInvariant();

    private static string NormalizeContext(string context) =>
        FormContexts.Values.FirstOrDefault(x =>
            x.Equals(context, StringComparison.OrdinalIgnoreCase)) ??
        (context ?? string.Empty).Trim();

    private static Guid? UserId(ClaimsPrincipal principal) =>
        Guid.TryParse(
            principal.FindFirstValue(ClaimTypes.NameIdentifier),
            out var userId)
            ? userId
            : null;

    private static AuditLog Audit(
        ClaimsPrincipal principal,
        string action,
        Guid definitionId,
        string summary) =>
        new()
        {
            ActorUserId = UserId(principal),
            ActorName = principal.FindFirstValue(ClaimTypes.Name) ?? "Unknown",
            Action = action,
            Resource = PermissionResources.FormConfiguration,
            EntityId = definitionId.ToString(),
            Summary = summary
        };

    private static FormCommandResult Fail(string error) =>
        FormCommandResult.Fail(error);
}
