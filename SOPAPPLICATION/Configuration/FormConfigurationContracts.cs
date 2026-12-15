using System.Security.Claims;

namespace SOPAPPLICATION.Configuration;

public sealed record CreateFormDefinitionCommand(
    string Name,
    string Resource,
    string Context,
    string LayoutJson);

public sealed record FormCommandResult(
    bool Succeeded,
    Guid? DefinitionId = null,
    Guid? VersionId = null,
    string? Error = null)
{
    public static FormCommandResult Fail(string error) =>
        new(false, Error: error);
}

public sealed record FormPreviewRequest(
    string Resource,
    string Context,
    Guid? RoleId,
    string Viewport,
    string Language,
    string SampleRecordJson,
    Guid? VersionId = null);

public sealed record FormPreviewResult(
    bool Succeeded,
    Guid? VersionId,
    string EffectiveLayoutJson,
    IReadOnlyList<string> Warnings,
    string? Error = null);

public interface IFormConfigurationService
{
    Task<FormCommandResult> CreateAsync(
        ClaimsPrincipal principal,
        CreateFormDefinitionCommand command,
        CancellationToken cancellationToken = default);

    Task<FormCommandResult> UpdateDraftAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        string layoutJson,
        CancellationToken cancellationToken = default);

    Task<FormCommandResult> MoveToTestAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<FormCommandResult> PublishAsync(
        ClaimsPrincipal principal,
        Guid versionId,
        long expectedVersion,
        CancellationToken cancellationToken = default);

    Task<FormCommandResult> CloneDraftAsync(
        ClaimsPrincipal principal,
        Guid sourceVersionId,
        CancellationToken cancellationToken = default);

    Task<FormPreviewResult> PreviewAsync(
        ClaimsPrincipal principal,
        FormPreviewRequest request,
        CancellationToken cancellationToken = default);
}

public interface IFormRuntimeService
{
    Task<FormPreviewResult> ResolveAsync(
        ClaimsPrincipal principal,
        string resource,
        string context,
        string recordJson,
        CancellationToken cancellationToken = default);
}
