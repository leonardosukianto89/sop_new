using System.Security.Claims;

namespace SOPAPPLICATION.Configuration;

public sealed record CustomFieldVersionCommand(
    string Label,
    string? Description,
    int? NumberPrecision,
    int? NumberScale,
    string DefaultKind,
    string? DefaultValueJson,
    string OptionsJson,
    string? ReferenceResource,
    bool AllowMultiple,
    bool IsRequired,
    bool IsSortable,
    bool IsFilterable,
    bool IsSearchable,
    bool IsExportable,
    bool IsSensitive,
    bool IsUnique);

public sealed record CreateCustomFieldCommand(
    string Resource,
    string FieldKey,
    string DataType,
    CustomFieldVersionCommand Version);

public sealed record CustomFieldCommandResult(
    bool Succeeded,
    Guid? DefinitionId = null,
    Guid? VersionId = null,
    string? Error = null)
{
    public static CustomFieldCommandResult Fail(string error) =>
        new(false, Error: error);
}

public sealed record CustomFieldValidationResult(
    bool Succeeded,
    string NormalizedJson,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings);

public interface ICustomFieldConfigurationService
{
    Task<CustomFieldCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateCustomFieldCommand command,
        CancellationToken cancellationToken = default);

    Task<CustomFieldCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CustomFieldVersionCommand command,
        CancellationToken cancellationToken = default);

    Task<CustomFieldCommandResult> TestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<CustomFieldCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<CustomFieldCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default);

    Task<CustomFieldCommandResult> InactivateAsync(
        ClaimsPrincipal principal,
        Guid definitionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);
}

public interface ICustomFieldRuntimeService
{
    // customDataJson is a patch: omitted keys retain their stored values and
    // explicit null clears an editable optional value. NormalizedJson contains
    // the complete storage object; project it with ProjectReadableAsync before
    // presenting it to the caller.
    Task<CustomFieldValidationResult> ValidateAndIndexAsync(
        ClaimsPrincipal principal,
        string resource,
        Guid entityId,
        string? customDataJson,
        string? existingCustomDataJson,
        bool isRecordActive,
        CancellationToken cancellationToken = default);

    // Prepare changes in the caller's unit of work; do not save independently.
    Task<CustomFieldValidationResult> PrepareMutationAsync(
        ClaimsPrincipal principal, string resource, Guid entityId,
        string? customDataJson, string? existingCustomDataJson, bool isRecordActive,
        string action, CancellationToken cancellationToken = default);

    Task<string> ProjectReadableAsync(
        ClaimsPrincipal principal,
        string resource,
        string? customDataJson,
        bool tableMode = false,
        CancellationToken cancellationToken = default);
}

public interface ICustomFieldIndexMaintenanceService
{
    Task<int> ProcessPendingAsync(
        CancellationToken cancellationToken = default);
}
